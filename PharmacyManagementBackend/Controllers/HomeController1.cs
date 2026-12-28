
using System;
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.ViewModels;

namespace PharmacyManagementBackend.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly IConfiguration _configuration;

        public HomeController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public IActionResult Index()
        {
            return RedirectToAction("Dashboard");
        }

        public IActionResult Dashboard(string? search)
        {
            var model = new DashboardViewModel();

            string connectionString =
                _configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException(
                    "Database connection string not found.");

            bool isAdmin = User.IsInRole("Admin");
            bool isPharmacist = User.IsInRole("Pharmacist");
            bool isCashier = User.IsInRole("Cashier");
            bool isCustomer = User.IsInRole("Customer");

            using (SqlConnection connection =
                   new SqlConnection(connectionString))
            {
                connection.Open();

                // CUSTOMER DASHBOARD
                if (isCustomer)
                {
                    EnsureImageColumn(connection);

                    string query = @"
                        SELECT
                            MedicineId,
                            Name,
                            GenericName,
                            Category,
                            UnitPrice,
                            StockQuantity,
                            ExpiryDate,
                            ImageUrl
                        FROM Medicines
                        WHERE
                            (@Search IS NULL
                            OR Name LIKE @Search
                            OR GenericName LIKE @Search
                            OR Category LIKE @Search)
                        ORDER BY Name";

                    using (SqlCommand command =
                           new SqlCommand(query, connection))
                    {
                        command.Parameters.Add(
                            "@Search", SqlDbType.NVarChar, 100).Value =
                            string.IsNullOrWhiteSpace(search)
                                ? DBNull.Value
                                : "%" + search.Trim() + "%";

                        using (SqlDataAdapter adapter =
                               new SqlDataAdapter(command))
                        {
                            DataTable medicines = new DataTable();

                            adapter.Fill(medicines);

                            ViewBag.CustomerMedicines = medicines;
                            ViewBag.Search = search;
                        }
                    }

                    return View(model);
                }

                // ADMIN DASHBOARD
                if (isAdmin)
                {
                    model.TotalUsers =
                        GetCount(connection, "Users");

                    model.TotalMedicines =
                        GetCount(connection, "Medicines");

                    model.TotalSuppliers =
                        GetCount(connection, "Suppliers");

                    model.TotalSales =
                        GetCount(connection, "Sales");

                    // Send data to Dashboard View
                    ViewBag.TotalUsers = model.TotalUsers;
                    ViewBag.TotalMedicines = model.TotalMedicines;
                    ViewBag.TotalSuppliers = model.TotalSuppliers;
                    ViewBag.TotalSales = model.TotalSales;

                    LoadLowStockMedicines(connection, model);
                    LoadRecentSales(connection, model);

                    ViewBag.LowStockMedicines =
                        model.LowStockMedicines;

                    ViewBag.RecentSales =
                        model.RecentSales;
                }

                // PHARMACIST DASHBOARD
                else if (isPharmacist)
                {
                    LoadLowStockMedicines(connection, model);

                    ViewBag.LowStockMedicines =
                        model.LowStockMedicines;
                }

                // CASHIER DASHBOARD
                else if (isCashier)
                {
                    LoadRecentSales(connection, model);

                    ViewBag.RecentSales =
                        model.RecentSales;
                }
            }

            return View(model);
        }

        // ENSURE IMAGE COLUMN EXISTS
        private void EnsureImageColumn(SqlConnection connection)
        {
            string query = @"
                IF COL_LENGTH('dbo.Medicines', 'ImageUrl') IS NULL
                BEGIN
                    ALTER TABLE dbo.Medicines
                    ADD ImageUrl NVARCHAR(500) NULL;
                END";

            using (SqlCommand command =
                   new SqlCommand(query, connection))
            {
                command.ExecuteNonQuery();
            }
        }

        // GET TABLE COUNT
        private int GetCount(
            SqlConnection connection,
            string tableName)
        {
            string query = $"SELECT COUNT(*) FROM [{tableName}]";

            using (SqlCommand command =
                   new SqlCommand(query, connection))
            {
                return Convert.ToInt32(
                    command.ExecuteScalar());
            }
        }

        // LOAD LOW STOCK MEDICINES
        private void LoadLowStockMedicines(
            SqlConnection connection,
            DashboardViewModel model)
        {
            string query = @"
                SELECT MedicineId, Name, StockQuantity
                FROM Medicines
                WHERE StockQuantity <= 10
                ORDER BY StockQuantity ASC";

            using (SqlCommand command =
                   new SqlCommand(query, connection))
            using (SqlDataReader reader =
                   command.ExecuteReader())
            {
                while (reader.Read())
                {
                    model.LowStockMedicines.Add(
                        new LowStockMedicine
                        {
                            MedicineId = reader.GetInt32(0),
                            Name = reader.GetString(1),
                            StockQuantity = reader.GetInt32(2)
                        });
                }
            }
        }

        // LOAD RECENT SALES
        private void LoadRecentSales(
            SqlConnection connection,
            DashboardViewModel model)
        {
            string query = @"
                SELECT TOP 5 SaleId, CustomerName, TotalAmount
                FROM Sales
                ORDER BY SaleId DESC";

            using (SqlCommand command =
                   new SqlCommand(query, connection))
            using (SqlDataReader reader =
                   command.ExecuteReader())
            {
                while (reader.Read())
                {
                    model.RecentSales.Add(
                        new RecentSale
                        {
                            SaleId = reader.GetInt32(0),

                            CustomerName = reader.IsDBNull(1)
                                ? "Unknown"
                                : reader.GetString(1),

                            TotalAmount = reader.GetDecimal(2)
                        });
                }
            }
        }
    }
}
