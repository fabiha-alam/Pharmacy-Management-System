
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace PharmacyManagementBackend.Controllers
{
    public class HomeController : Controller
    {
        private readonly IConfiguration _configuration;

        public HomeController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            ViewData["Title"] = "Privacy Policy";
            ViewData["LastUpdated"] = "December 22, 2026";
            return View();
        }

        [Authorize(Roles = "Manager,Pharmacist,Cashier")]
        public IActionResult Dashboard()
        {
            return View();
        }

        [Authorize(Roles = "Manager,Pharmacist,Cashier")]
        [HttpGet]
        public async Task<IActionResult> DashboardData()
        {
            var role = NormalizeRole(User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value);
            if (role == null)
                return Forbid();

            var connectionString = _configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
                return StatusCode(500, new { message = "Database connection is not configured." });

            try
            {
                await using var connection = new SqlConnection(connectionString);
                await connection.OpenAsync();

                var counts = new Dictionary<string, int>();
                if (role == "Manager")
                    counts["Users"] = await ScalarCountAsync(connection, "SELECT COUNT(*) FROM Users");
                counts["Medicines"] = await ScalarCountAsync(connection, "SELECT COUNT(*) FROM Medicines");
                if (role != "Cashier")
                    counts["Suppliers"] = await ScalarCountAsync(connection, "SELECT COUNT(*) FROM Suppliers");
                counts["Sales"] = await ScalarCountAsync(connection, "SELECT COUNT(*) FROM Sales");

                var lowStock = await QueryIntAsync(connection,
                    "SELECT COUNT(*) FROM Medicines WHERE StockQuantity <= 20");

                var recentSales = await QueryRecentSalesAsync(connection);
                var medicines = await QueryMedicinesAsync(connection);
                var suppliers = role == "Cashier"
                    ? new List<object>()
                    : await QuerySuppliersAsync(connection);
                var users = role == "Manager"
                    ? await QueryUsersAsync(connection)
                    : new List<object>();

                var permissions = new
                {
                    overview = true,
                    users = role == "Manager",
                    medicines = true,
                    suppliers = role != "Cashier",
                    sales = true
                };

                return Ok(new
                {
                    role,
                    permissions,
                    counts,
                    lowStock,
                    recentSales,
                    medicines,
                    suppliers,
                    users
                });
            }
            catch (SqlException)
            {
                return StatusCode(503, new { message = "Database unavailable." });
            }
        }

        private static string? NormalizeRole(string? role)
        {
            if (string.Equals(role, "Manager", System.StringComparison.OrdinalIgnoreCase))
                return "Manager";
            if (string.Equals(role, "Pharmacist", System.StringComparison.OrdinalIgnoreCase))
                return "Pharmacist";
            if (string.Equals(role, "Cashier", System.StringComparison.OrdinalIgnoreCase))
                return "Cashier";
            return null;
        }

        private static async Task<int> ScalarCountAsync(SqlConnection connection, string sql)
        {
            await using var command = new SqlCommand(sql, connection);
            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        private static async Task<int> QueryIntAsync(SqlConnection connection, string sql)
        {
            await using var command = new SqlCommand(sql, connection);
            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        private static async Task<List<object>> QueryRecentSalesAsync(SqlConnection connection)
        {
            await using var command = new SqlCommand(
                "SELECT TOP 8 SaleId, CustomerName, TotalAmount FROM Sales ORDER BY SaleId DESC",
                connection);
            await using var reader = await command.ExecuteReaderAsync();

            var rows = new List<object>();
            while (await reader.ReadAsync())
            {
                rows.Add(new
                {
                    id = reader.GetInt32(0),
                    customer = reader.IsDBNull(1) ? "Walk-in customer" : reader.GetString(1),
                    total = reader.GetDecimal(2)
                });
            }
            return rows;
        }

        private static async Task<List<object>> QueryMedicinesAsync(SqlConnection connection)
        {
            await using var command = new SqlCommand(
                "SELECT TOP 10 Name, Category, StockQuantity, UnitPrice, ExpiryDate FROM Medicines ORDER BY MedicineId DESC",
                connection);
            await using var reader = await command.ExecuteReaderAsync();

            var rows = new List<object>();
            while (await reader.ReadAsync())
            {
                rows.Add(new
                {
                    name = reader.GetString(0),
                    category = reader.IsDBNull(1) ? "-" : reader.GetString(1),
                    stock = reader.GetInt32(2),
                    price = reader.GetDecimal(3),
                    expiry = reader.GetDateTime(4).ToString("yyyy-MM-dd")
                });
            }
            return rows;
        }

        private static async Task<List<object>> QuerySuppliersAsync(SqlConnection connection)
        {
            await using var command = new SqlCommand(
                "SELECT TOP 10 CompanyName, ContactPerson, Phone, Email FROM Suppliers ORDER BY SupplierId DESC",
                connection);
            await using var reader = await command.ExecuteReaderAsync();

            var rows = new List<object>();
            while (await reader.ReadAsync())
            {
                rows.Add(new
                {
                    company = reader.GetString(0),
                    contact = reader.IsDBNull(1) ? "-" : reader.GetString(1),
                    phone = reader.IsDBNull(2) ? "-" : reader.GetString(2),
                    email = reader.IsDBNull(3) ? "-" : reader.GetString(3)
                });
            }
            return rows;
        }

        private static async Task<List<object>> QueryUsersAsync(SqlConnection connection)
        {
            await using var command = new SqlCommand(
                "SELECT TOP 10 FullName, Email, Role FROM Users ORDER BY UserId DESC",
                connection);
            await using var reader = await command.ExecuteReaderAsync();

            var rows = new List<object>();
            while (await reader.ReadAsync())
            {
                rows.Add(new
                {
                    name = reader.GetString(0),
                    email = reader.GetString(1),
                    role = reader.GetString(2)
                });
            }
            return rows;
        }
    }
}
