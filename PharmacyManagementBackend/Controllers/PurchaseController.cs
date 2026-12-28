using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    [Authorize(Roles = "Admin")]
    public class PurchaseController : Controller
    {
        private readonly IConfiguration _configuration;

        public PurchaseController(IConfiguration configuration)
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
            var purchases = new List<Purchase>();

            using var con = GetConnection();
            using var cmd = new SqlCommand(
                @"SELECT p.PurchaseId, p.SupplierId, p.UserId,
                         p.TotalCost, s.CompanyName
                  FROM Purchases p
                  INNER JOIN Suppliers s ON p.SupplierId=s.SupplierId
                  ORDER BY p.PurchaseId DESC", con);

            con.Open();
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                purchases.Add(new Purchase
                {
                    PurchaseId = reader.GetInt32(0),
                    SupplierId = reader.GetInt32(1),
                    UserId = reader.GetInt32(2),
                    TotalCost = reader.GetDecimal(3),
                    SupplierName = reader.GetString(4)
                });
            }

            return View(purchases);
        }

        [HttpGet]
        public IActionResult Create()
        {
            LoadDropdowns();
            return View(new PurchaseViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(PurchaseViewModel model)
        {
            if (model.Items == null || !model.Items.Any())
            {
                ModelState.AddModelError("", "Add at least one medicine.");
            }

            if (model.Items != null &&
                model.Items.Any(x => x.MedicineId <= 0 ||
                                     x.Quantity <= 0 ||
                                     x.BuyPrice <= 0))
            {
                ModelState.AddModelError("", "Enter valid medicine, quantity and buy price.");
            }

            if (!ModelState.IsValid)
            {
                LoadDropdowns();
                return View(model);
            }

            if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId))
            {
                return Unauthorized("User ID not found. Please log in again.");
            }

            using var con = GetConnection();
            con.Open();

            using var transaction = con.BeginTransaction();

            try
            {
                using (var checkSupplier = new SqlCommand(
                    "SELECT COUNT(*) FROM Suppliers WHERE SupplierId=@id",
                    con, transaction))
                {
                    checkSupplier.Parameters.AddWithValue("@id", model.SupplierId);

                    if ((int)checkSupplier.ExecuteScalar()! == 0)
                    {
                        throw new Exception("Selected supplier does not exist.");
                    }
                }

                decimal totalCost = 0;

                foreach (var item in model.Items)
                {
                    totalCost += item.Quantity * item.BuyPrice;
                }

                int purchaseId;

                using (var cmd = new SqlCommand(
                    @"INSERT INTO Purchases
                      (SupplierId, UserId, TotalCost)
                      OUTPUT INSERTED.PurchaseId
                      VALUES (@SupplierId, @UserId, @TotalCost)",
                    con, transaction))
                {
                    cmd.Parameters.AddWithValue("@SupplierId", model.SupplierId);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.Parameters.AddWithValue("@TotalCost", totalCost);

                    purchaseId = (int)cmd.ExecuteScalar()!;
                }

                foreach (var item in model.Items)
                {
                    decimal buyPrice = item.BuyPrice;

                    using (var checkMedicine = new SqlCommand(
                        @"SELECT COUNT(*) FROM Medicines
                          WHERE MedicineId=@MedicineId",
                        con, transaction))
                    {
                        checkMedicine.Parameters.AddWithValue(
                            "@MedicineId", item.MedicineId);

                        if ((int)checkMedicine.ExecuteScalar()! == 0)
                            throw new Exception("A selected medicine was not found.");
                    }

                    using (var itemCmd = new SqlCommand(
                        @"INSERT INTO PurchaseItems
                          (PurchaseId, MedicineId, Quantity, BuyPrice)
                          VALUES (@PurchaseId, @MedicineId, @Quantity, @BuyPrice)",
                        con, transaction))
                    {
                        itemCmd.Parameters.AddWithValue("@PurchaseId", purchaseId);
                        itemCmd.Parameters.AddWithValue("@MedicineId", item.MedicineId);
                        itemCmd.Parameters.AddWithValue("@Quantity", item.Quantity);
                        itemCmd.Parameters.AddWithValue("@BuyPrice", buyPrice);

                        itemCmd.ExecuteNonQuery();
                    }

                    using (var stockCmd = new SqlCommand(
                        @"UPDATE Medicines
                          SET StockQuantity = StockQuantity + @Quantity
                          WHERE MedicineId = @MedicineId",
                        con, transaction))
                    {
                        stockCmd.Parameters.AddWithValue("@Quantity", item.Quantity);
                        stockCmd.Parameters.AddWithValue("@MedicineId", item.MedicineId);

                        stockCmd.ExecuteNonQuery();
                    }
                }

                transaction.Commit();

                TempData["Success"] =
                    "Purchase completed and medicine stock updated successfully.";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                ModelState.AddModelError("", ex.Message);
                LoadDropdowns();
                return View(model);
            }
        }

        private void LoadDropdowns()
        {
            var suppliers = new List<SelectListItem>();
            var medicines = new List<SelectListItem>();

            using var con = GetConnection();
            con.Open();

            using (var cmd = new SqlCommand(
                "SELECT SupplierId, CompanyName FROM Suppliers ORDER BY CompanyName",
                con))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    suppliers.Add(new SelectListItem
                    {
                        Value = reader.GetInt32(0).ToString(),
                        Text = reader.GetString(1)
                    });
                }
            }

            using (var cmd = new SqlCommand(
                "SELECT MedicineId, Name FROM Medicines ORDER BY Name", con))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    medicines.Add(new SelectListItem
                    {
                        Value = reader.GetInt32(0).ToString(),
                        Text = reader.GetString(1)
                    });
                }
            }

            ViewBag.Suppliers = suppliers;
            ViewBag.Medicines = medicines;
        }
    }
}