using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminOrderController : Controller
    {
        private readonly IConfiguration _configuration;

        public AdminOrderController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private SqlConnection GetConnection()
        {
            return new SqlConnection(
                _configuration.GetConnectionString("Default"));
        }

        public IActionResult Index()
        {
            List<AdminOrderViewModel> orders = new();

            using SqlConnection connection = GetConnection();
            connection.Open();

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
                LEFT JOIN SaleItems si ON s.SaleId = si.SaleId
                LEFT JOIN Medicines m ON si.MedicineId = m.MedicineId
                ORDER BY s.SaleId DESC";

            using SqlCommand command = new(query, connection);
            using SqlDataReader reader = command.ExecuteReader();

            Dictionary<int, AdminOrderViewModel> orderDictionary = new();

            while (reader.Read())
            {
                int saleId = reader.GetInt32(reader.GetOrdinal("SaleId"));

                if (!orderDictionary.ContainsKey(saleId))
                {
                    var order = new AdminOrderViewModel
                    {
                        SaleId = saleId,
                        UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                        CustomerName = reader["CustomerName"]?.ToString() ?? "",
                        DeliveryAddress = reader["DeliveryAddress"] == DBNull.Value
                            ? ""
                            : reader["DeliveryAddress"].ToString()!,
                        TotalAmount = reader.GetDecimal(reader.GetOrdinal("TotalAmount")),
                        OrderStatus = reader["OrderStatus"]?.ToString() ?? "Pending"
                    };

                    orderDictionary.Add(saleId, order);
                    orders.Add(order);
                }

                if (reader["MedicineId"] != DBNull.Value)
                {
                    orderDictionary[saleId].Items.Add(
                        new AdminOrderItemViewModel
                        {
                            MedicineId = reader.GetInt32(reader.GetOrdinal("MedicineId")),
                            MedicineName = reader["MedicineName"]?.ToString() ?? "Unknown",
                            Quantity = reader.GetInt32(reader.GetOrdinal("Quantity")),
                            UnitPrice = reader.GetDecimal(reader.GetOrdinal("UnitPrice"))
                        });
                }
            }

            return View(orders);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateStatus(int saleId, string orderStatus)
        {
            string[] allowedStatuses =
            {
                "Pending",
                "Approved",
                "Processing",
                "Completed",
                "Cancelled"
            };

            if (!allowedStatuses.Contains(orderStatus))
            {
                TempData["Error"] = "Invalid order status.";
                return RedirectToAction("Index");
            }

            using SqlConnection connection = GetConnection();
            connection.Open();

            string query = @"
                UPDATE Sales
                SET OrderStatus = @OrderStatus
                WHERE SaleId = @SaleId";

            using SqlCommand command = new(query, connection);

            command.Parameters.AddWithValue("@OrderStatus", orderStatus);
            command.Parameters.AddWithValue("@SaleId", saleId);

            int rowsAffected = command.ExecuteNonQuery();

            if (rowsAffected > 0)
            {
                TempData["Success"] = "Order status updated successfully!";
            }
            else
            {
                TempData["Error"] = "Order not found.";
            }

            return RedirectToAction("Index");
        }
    }
}