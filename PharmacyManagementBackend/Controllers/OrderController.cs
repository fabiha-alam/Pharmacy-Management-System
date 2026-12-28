
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    [Authorize]
    public class OrderController : Controller
    {
        private readonly string _connectionString;

        public OrderController(IConfiguration configuration)
        {
            _connectionString =
                configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException(
                    "Connection string not found.");
        }

        // CUSTOMER ORDER HISTORY
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> MyOrders()
        {
            int userId = GetUserId();

            var orders = new List<OrderViewModel>();

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"
                SELECT
                    s.SaleId,
                    s.UserId,
                    s.CustomerName,
                    s.DeliveryAddress,
                    s.TotalAmount,
                    s.OrderStatus,
                    si.MedicineId,
                    m.Name AS MedicineName,
                    si.Quantity,
                    si.UnitPrice
                FROM Sales s
                LEFT JOIN SaleItems si
                    ON s.SaleId = si.SaleId
                LEFT JOIN Medicines m
                    ON si.MedicineId = m.MedicineId
                WHERE s.UserId = @UserId
                ORDER BY s.SaleId DESC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);

            using var reader = await cmd.ExecuteReaderAsync();

            var orderDictionary =
                new Dictionary<int, OrderViewModel>();

            while (await reader.ReadAsync())
            {
                int saleId = reader.GetInt32(
                    reader.GetOrdinal("SaleId"));

                if (!orderDictionary.ContainsKey(saleId))
                {
                    var order = new OrderViewModel
                    {
                        SaleId = saleId,

                        UserId = reader.GetInt32(
                            reader.GetOrdinal("UserId")),

                        CustomerName =
                            reader["CustomerName"]?.ToString() ?? "",

                        DeliveryAddress =
                            reader["DeliveryAddress"] == DBNull.Value
                                ? ""
                                : reader["DeliveryAddress"].ToString()!,

                        TotalAmount = reader.GetDecimal(
                            reader.GetOrdinal("TotalAmount")),

                        OrderStatus =
                            reader["OrderStatus"]?.ToString() ?? "Pending"
                    };

                    orderDictionary.Add(saleId, order);
                    orders.Add(order);
                }

                if (reader["MedicineId"] != DBNull.Value)
                {
                    orderDictionary[saleId].Items.Add(
                        new OrderItemViewModel
                        {
                            MedicineId = reader.GetInt32(
                                reader.GetOrdinal("MedicineId")),

                            MedicineName =
                                reader["MedicineName"]?.ToString()
                                ?? "Unknown Medicine",

                            Quantity = reader.GetInt32(
                                reader.GetOrdinal("Quantity")),

                            UnitPrice = reader.GetDecimal(
                                reader.GetOrdinal("UnitPrice"))
                        });
                }
            }

            return View(orders);
        }

        // PLACE ORDER
        [Authorize(Roles = "Customer")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(
            int medicineId,
            int quantity,
            string deliveryAddress)
        {
            if (quantity <= 0)
            {
                TempData["Error"] = "Please enter a valid quantity.";
                return RedirectToAction("Dashboard", "Home");
            }

            if (string.IsNullOrWhiteSpace(deliveryAddress))
            {
                TempData["Error"] =
                    "Please enter your delivery address.";

                return RedirectToAction("Dashboard", "Home");
            }

            deliveryAddress = deliveryAddress.Trim();

            if (deliveryAddress.Length > 500)
            {
                TempData["Error"] =
                    "Delivery address cannot exceed 500 characters.";

                return RedirectToAction("Dashboard", "Home");
            }

            int userId = GetUserId();

            using var conn = new SqlConnection(_connectionString);
            await conn.OpenAsync();

            using var transaction =
                await conn.BeginTransactionAsync();

            try
            {
                string customerName;
                decimal unitPrice;
                int stockQuantity;

                // GET CUSTOMER NAME
                using (var userCmd = new SqlCommand(
                    @"SELECT FullName
                      FROM Users
                      WHERE UserId = @UserId",
                    conn,
                    (SqlTransaction)transaction))
                {
                    userCmd.Parameters.AddWithValue("@UserId", userId);

                    var name = await userCmd.ExecuteScalarAsync();

                    if (name == null || name == DBNull.Value)
                    {
                        throw new Exception("Customer not found.");
                    }

                    customerName = name.ToString()!;
                }

                // CHECK MEDICINE STOCK AND PRICE
                using (var medicineCmd = new SqlCommand(
                    @"SELECT UnitPrice, StockQuantity
                      FROM Medicines WITH (UPDLOCK, HOLDLOCK)
                      WHERE MedicineId = @MedicineId",
                    conn,
                    (SqlTransaction)transaction))
                {
                    medicineCmd.Parameters.AddWithValue(
                        "@MedicineId", medicineId);

                    using var medicineReader =
                        await medicineCmd.ExecuteReaderAsync();

                    if (!await medicineReader.ReadAsync())
                    {
                        throw new Exception("Medicine not found.");
                    }

                    unitPrice = medicineReader.GetDecimal(0);
                    stockQuantity = medicineReader.GetInt32(1);
                }

                if (stockQuantity < quantity)
                {
                    throw new Exception(
                        "Insufficient medicine stock.");
                }

                decimal totalAmount = unitPrice * quantity;

                // CREATE SALES RECORD
                int saleId;

                using (var saleCmd = new SqlCommand(
                    @"INSERT INTO Sales
                      (UserId, CustomerName, TotalAmount,
                       OrderStatus, DeliveryAddress)
                      OUTPUT INSERTED.SaleId
                      VALUES
                      (@UserId, @CustomerName, @TotalAmount,
                       'Pending', @DeliveryAddress)",
                    conn,
                    (SqlTransaction)transaction))
                {
                    saleCmd.Parameters.AddWithValue("@UserId", userId);

                    saleCmd.Parameters.AddWithValue(
                        "@CustomerName", customerName);

                    saleCmd.Parameters.AddWithValue(
                        "@TotalAmount", totalAmount);

                    saleCmd.Parameters.AddWithValue(
                        "@DeliveryAddress", deliveryAddress);

                    saleId = Convert.ToInt32(
                        await saleCmd.ExecuteScalarAsync());
                }

                // CREATE SALE ITEM
                using (var itemCmd = new SqlCommand(
                    @"INSERT INTO SaleItems
                      (SaleId, MedicineId, Quantity, UnitPrice)
                      VALUES
                      (@SaleId, @MedicineId, @Quantity, @UnitPrice)",
                    conn,
                    (SqlTransaction)transaction))
                {
                    itemCmd.Parameters.AddWithValue("@SaleId", saleId);

                    itemCmd.Parameters.AddWithValue(
                        "@MedicineId", medicineId);

                    itemCmd.Parameters.AddWithValue(
                        "@Quantity", quantity);

                    itemCmd.Parameters.AddWithValue(
                        "@UnitPrice", unitPrice);

                    await itemCmd.ExecuteNonQueryAsync();
                }

                // REDUCE MEDICINE STOCK
                using (var stockCmd = new SqlCommand(
                    @"UPDATE Medicines
                      SET StockQuantity = StockQuantity - @Quantity
                      WHERE MedicineId = @MedicineId
                      AND StockQuantity >= @Quantity",
                    conn,
                    (SqlTransaction)transaction))
                {
                    stockCmd.Parameters.AddWithValue(
                        "@Quantity", quantity);

                    stockCmd.Parameters.AddWithValue(
                        "@MedicineId", medicineId);

                    int affected =
                        await stockCmd.ExecuteNonQueryAsync();

                    if (affected != 1)
                    {
                        throw new Exception("Stock update failed.");
                    }
                }

                await transaction.CommitAsync();

                TempData["Success"] =
                    "Order placed successfully!";

                return RedirectToAction(nameof(MyOrders));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                TempData["Error"] = ex.Message;

                return RedirectToAction("Dashboard", "Home");
            }
        }

        // GET USER ID FROM LOGIN CLAIM
        private int GetUserId()
        {
            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (!int.TryParse(userId, out int id))
            {
                throw new UnauthorizedAccessException(
                    "User ID not found. Please logout and login again.");
            }

            return id;
        }
    }
}
