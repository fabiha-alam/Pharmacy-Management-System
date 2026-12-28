
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    [Authorize(Roles = "Cashier")]
    public class SalesController : Controller
    {
        private readonly IConfiguration _configuration;

        public SalesController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private SqlConnection GetConnection()
        {
            return new SqlConnection(
                _configuration.GetConnectionString("Default"));
        }

        // SALES HISTORY
        public IActionResult Index()
        {
            var sales = new List<SaleViewModel>();

            using var con = GetConnection();

            using var cmd = new SqlCommand(
                @"SELECT SaleId, CustomerName, TotalAmount, DeliveryAddress
                  FROM Sales
                  WHERE OrderStatus = 'Completed'
                  ORDER BY SaleId DESC", con);

            con.Open();

            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                sales.Add(new SaleViewModel
                {
                    SaleId = reader.GetInt32(0),
                    CustomerName = reader.GetString(1),
                    TotalAmount = reader.GetDecimal(2),
                    DeliveryAddress = reader.IsDBNull(3)
                        ? null
                        : reader.GetString(3)
                });
            }

            return View(sales);
        }

        // CREATE SALE PAGE
        [HttpGet]
        public IActionResult Create()
        {
            LoadMedicines();

            return View(new SaleViewModel());
        }

        // SAVE SALE
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(SaleViewModel model)
        {
            if (model.Items == null || !model.Items.Any())
            {
                ModelState.AddModelError(
                    "",
                    "Please add at least one medicine.");
            }

            if (model.Items != null &&
                model.Items.Any(x =>
                    x.MedicineId <= 0 || x.Quantity <= 0))
            {
                ModelState.AddModelError(
                    "",
                    "Enter valid medicine and quantity.");
            }

            if (!ModelState.IsValid)
            {
                LoadMedicines();
                return View(model);
            }

            if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int userId))
            {
                return Unauthorized(
                    "User ID not found. Please log in again.");
            }

            using var con = GetConnection();

            con.Open();

            using var transaction = con.BeginTransaction();

            try
            {
                decimal totalAmount = 0;

                var verifiedItems = new List<SaleItemViewModel>();

                // VERIFY MEDICINES AND STOCK
                foreach (var item in model.Items)
                {
                    using var cmd = new SqlCommand(
                        @"SELECT Name, UnitPrice, StockQuantity
                          FROM Medicines WITH (UPDLOCK, HOLDLOCK)
                          WHERE MedicineId = @MedicineId",
                        con,
                        transaction);

                    cmd.Parameters.AddWithValue(
                        "@MedicineId",
                        item.MedicineId);

                    string medicineName;
                    decimal unitPrice;
                    int stock;

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            throw new Exception(
                                "Medicine not found.");
                        }

                        medicineName = reader.GetString(0);
                        unitPrice = reader.GetDecimal(1);
                        stock = reader.GetInt32(2);
                    }

                    if (stock < item.Quantity)
                    {
                        throw new Exception(
                            $"Insufficient stock for {medicineName}. " +
                            $"Available stock: {stock}");
                    }

                    var verifiedItem = new SaleItemViewModel
                    {
                        MedicineId = item.MedicineId,
                        MedicineName = medicineName,
                        Quantity = item.Quantity,
                        UnitPrice = unitPrice
                    };

                    verifiedItems.Add(verifiedItem);

                    totalAmount += unitPrice * item.Quantity;
                }

                // INSERT SALES
                int saleId;

                using (var cmd = new SqlCommand(
                    @"INSERT INTO Sales
                      (UserId, CustomerName, TotalAmount,
                       OrderStatus, DeliveryAddress)
                      OUTPUT INSERTED.SaleId
                      VALUES
                      (@UserId, @CustomerName, @TotalAmount,
                       'Completed', @DeliveryAddress)",
                    con,
                    transaction))
                {
                    cmd.Parameters.AddWithValue(
                        "@UserId", userId);

                    cmd.Parameters.AddWithValue(
                        "@CustomerName", model.CustomerName);

                    cmd.Parameters.AddWithValue(
                        "@TotalAmount", totalAmount);

                    cmd.Parameters.AddWithValue(
                        "@DeliveryAddress",
                        (object?)model.DeliveryAddress ?? DBNull.Value);

                    saleId = (int)cmd.ExecuteScalar()!;
                }

                // INSERT SALE ITEMS AND REDUCE STOCK
                foreach (var item in verifiedItems)
                {
                    using (var itemCmd = new SqlCommand(
                        @"INSERT INTO SaleItems
                          (SaleId, MedicineId, Quantity, UnitPrice)
                          VALUES
                          (@SaleId, @MedicineId, @Quantity, @UnitPrice)",
                        con,
                        transaction))
                    {
                        itemCmd.Parameters.AddWithValue(
                            "@SaleId", saleId);

                        itemCmd.Parameters.AddWithValue(
                            "@MedicineId", item.MedicineId);

                        itemCmd.Parameters.AddWithValue(
                            "@Quantity", item.Quantity);

                        itemCmd.Parameters.AddWithValue(
                            "@UnitPrice", item.UnitPrice);

                        itemCmd.ExecuteNonQuery();
                    }

                    using (var stockCmd = new SqlCommand(
                        @"UPDATE Medicines
                          SET StockQuantity = StockQuantity - @Quantity
                          WHERE MedicineId = @MedicineId
                          AND StockQuantity >= @Quantity",
                        con,
                        transaction))
                    {
                        stockCmd.Parameters.AddWithValue(
                            "@Quantity", item.Quantity);

                        stockCmd.Parameters.AddWithValue(
                            "@MedicineId", item.MedicineId);

                        if (stockCmd.ExecuteNonQuery() == 0)
                        {
                            throw new Exception(
                                $"Stock update failed for {item.MedicineName}.");
                        }
                    }
                }

                transaction.Commit();

                TempData["Success"] =
                    $"Sale completed successfully! Invoice No: {saleId}";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                transaction.Rollback();

                ModelState.AddModelError("", ex.Message);

                LoadMedicines();

                return View(model);
            }
        }

        // LOAD AVAILABLE MEDICINES
        private void LoadMedicines()
        {
            var medicines = new List<Medicine>();

            using var con = GetConnection();

            using var cmd = new SqlCommand(
                @"SELECT MedicineId, Name, UnitPrice, StockQuantity
                  FROM Medicines
                  WHERE StockQuantity > 0
                  ORDER BY Name",
                con);

            con.Open();

            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                medicines.Add(new Medicine
                {
                    MedicineId = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    UnitPrice = reader.GetDecimal(2),
                    StockQuantity = reader.GetInt32(3)
                });
            }

            ViewBag.Medicines = medicines;
        }
    }
}
