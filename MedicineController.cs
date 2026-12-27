
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    [Authorize]
    public class MedicineController : Controller
    {
        private readonly IConfiguration _configuration;

        public MedicineController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private SqlConnection GetConnection()
        {
            string connectionString =
                _configuration.GetConnectionString("Default")!;

            return new SqlConnection(connectionString);
        }

        // Automatically create ImageUrl column if it does not exist.
        private void EnsureImageColumn(SqlConnection connection)
        {
            string query = @"
                IF COL_LENGTH('dbo.Medicines', 'ImageUrl') IS NULL
                BEGIN
                    ALTER TABLE dbo.Medicines
                    ADD ImageUrl NVARCHAR(500) NULL;
                END";

            using SqlCommand command = new SqlCommand(query, connection);
            command.ExecuteNonQuery();
        }

        // Medicine List + Search
        [HttpGet]
        public IActionResult Index(string? search)
        {
            List<Medicine> medicines = new List<Medicine>();

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();
                EnsureImageColumn(connection);

                string query = @"
                    SELECT MedicineId, Name, GenericName, Category,
                           UnitPrice, StockQuantity, ExpiryDate,
                           CreatedAt, ImageUrl
                    FROM Medicines
                    WHERE
                        (@Search IS NULL
                        OR Name LIKE '%' + @Search + '%'
                        OR GenericName LIKE '%' + @Search + '%'
                        OR Category LIKE '%' + @Search + '%')
                    ORDER BY MedicineId DESC";

                using SqlCommand command =
                    new SqlCommand(query, connection);

                command.Parameters.AddWithValue(
                    "@Search",
                    string.IsNullOrWhiteSpace(search)
                        ? DBNull.Value
                        : search.Trim());

                using SqlDataReader reader = command.ExecuteReader();

                while (reader.Read())
                {
                    medicines.Add(new Medicine
                    {
                        MedicineId = Convert.ToInt32(reader["MedicineId"]),
                        Name = reader["Name"].ToString()!,
                        GenericName = reader["GenericName"] == DBNull.Value
                            ? null : reader["GenericName"].ToString(),
                        Category = reader["Category"] == DBNull.Value
                            ? null : reader["Category"].ToString(),
                        UnitPrice = Convert.ToDecimal(reader["UnitPrice"]),
                        StockQuantity = Convert.ToInt32(reader["StockQuantity"]),
                        ExpiryDate = reader["ExpiryDate"] == DBNull.Value
                            ? null : Convert.ToDateTime(reader["ExpiryDate"]),
                        CreatedAt = reader["CreatedAt"] == DBNull.Value
                            ? null : Convert.ToDateTime(reader["CreatedAt"]),
                        ImageUrl = reader["ImageUrl"] == DBNull.Value
                            ? null : reader["ImageUrl"].ToString()
                    });
                }
            }

            ViewBag.Search = search;
            return View(medicines);
        }

        // Admin Only: Create GET
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // Admin Only: Create POST
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Medicine medicine)
        {
            if (!ModelState.IsValid)
                return View(medicine);

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();
                EnsureImageColumn(connection);

                string query = @"
                    INSERT INTO Medicines
                    (Name, GenericName, Category, UnitPrice,
                     StockQuantity, ExpiryDate, CreatedAt, ImageUrl)
                    VALUES
                    (@Name, @GenericName, @Category, @UnitPrice,
                     @StockQuantity, @ExpiryDate, GETDATE(), @ImageUrl)";

                using SqlCommand command =
                    new SqlCommand(query, connection);

                command.Parameters.AddWithValue("@Name", medicine.Name);
                command.Parameters.AddWithValue("@GenericName",
                    (object?)medicine.GenericName ?? DBNull.Value);
                command.Parameters.AddWithValue("@Category",
                    (object?)medicine.Category ?? DBNull.Value);
                command.Parameters.AddWithValue("@UnitPrice", medicine.UnitPrice);
                command.Parameters.AddWithValue("@StockQuantity", medicine.StockQuantity);
                command.Parameters.AddWithValue("@ExpiryDate",
                    (object?)medicine.ExpiryDate ?? DBNull.Value);
                command.Parameters.AddWithValue("@ImageUrl",
                    (object?)medicine.ImageUrl ?? DBNull.Value);

                command.ExecuteNonQuery();
            }

            return RedirectToAction("Index");
        }

        // Admin Only: Edit GET
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Edit(int id)
        {
            Medicine? medicine = null;

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();
                EnsureImageColumn(connection);

                string query = @"
                    SELECT MedicineId, Name, GenericName, Category,
                           UnitPrice, StockQuantity, ExpiryDate,
                           CreatedAt, ImageUrl
                    FROM Medicines
                    WHERE MedicineId = @MedicineId";

                using SqlCommand command =
                    new SqlCommand(query, connection);

                command.Parameters.AddWithValue("@MedicineId", id);

                using SqlDataReader reader = command.ExecuteReader();

                if (reader.Read())
                {
                    medicine = new Medicine
                    {
                        MedicineId = Convert.ToInt32(reader["MedicineId"]),
                        Name = reader["Name"].ToString()!,
                        GenericName = reader["GenericName"] == DBNull.Value
                            ? null : reader["GenericName"].ToString(),
                        Category = reader["Category"] == DBNull.Value
                            ? null : reader["Category"].ToString(),
                        UnitPrice = Convert.ToDecimal(reader["UnitPrice"]),
                        StockQuantity = Convert.ToInt32(reader["StockQuantity"]),
                        ExpiryDate = reader["ExpiryDate"] == DBNull.Value
                            ? null : Convert.ToDateTime(reader["ExpiryDate"]),
                        CreatedAt = reader["CreatedAt"] == DBNull.Value
                            ? null : Convert.ToDateTime(reader["CreatedAt"]),
                        ImageUrl = reader["ImageUrl"] == DBNull.Value
                            ? null : reader["ImageUrl"].ToString()
                    };
                }
            }

            if (medicine == null)
                return NotFound();

            return View(medicine);
        }

        // Admin Only: Edit POST
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Medicine medicine)
        {
            if (!ModelState.IsValid)
                return View(medicine);

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();
                EnsureImageColumn(connection);

                string query = @"
                    UPDATE Medicines
                    SET Name = @Name,
                        GenericName = @GenericName,
                        Category = @Category,
                        UnitPrice = @UnitPrice,
                        StockQuantity = @StockQuantity,
                        ExpiryDate = @ExpiryDate,
                        ImageUrl = @ImageUrl
                    WHERE MedicineId = @MedicineId";

                using SqlCommand command =
                    new SqlCommand(query, connection);

                command.Parameters.AddWithValue("@MedicineId", medicine.MedicineId);
                command.Parameters.AddWithValue("@Name", medicine.Name);
                command.Parameters.AddWithValue("@GenericName",
                    (object?)medicine.GenericName ?? DBNull.Value);
                command.Parameters.AddWithValue("@Category",
                    (object?)medicine.Category ?? DBNull.Value);
                command.Parameters.AddWithValue("@UnitPrice", medicine.UnitPrice);
                command.Parameters.AddWithValue("@StockQuantity", medicine.StockQuantity);
                command.Parameters.AddWithValue("@ExpiryDate",
                    (object?)medicine.ExpiryDate ?? DBNull.Value);
                command.Parameters.AddWithValue("@ImageUrl",
                    (object?)medicine.ImageUrl ?? DBNull.Value);

                int rowsAffected = command.ExecuteNonQuery();

                if (rowsAffected == 0)
                    return NotFound();
            }

            return RedirectToAction("Index");
        }

        // Pharmacist Only: Update Stock GET
        [Authorize(Roles = "Pharmacist")]
        [HttpGet]
        public IActionResult UpdateStock(int id)
        {
            Medicine? medicine = null;

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT MedicineId, Name, StockQuantity
                    FROM Medicines
                    WHERE MedicineId = @MedicineId";

                using SqlCommand command =
                    new SqlCommand(query, connection);

                command.Parameters.AddWithValue("@MedicineId", id);

                using SqlDataReader reader = command.ExecuteReader();

                if (reader.Read())
                {
                    medicine = new Medicine
                    {
                        MedicineId = Convert.ToInt32(reader["MedicineId"]),
                        Name = reader["Name"].ToString()!,
                        StockQuantity = Convert.ToInt32(reader["StockQuantity"])
                    };
                }
            }

            if (medicine == null)
                return NotFound();

            return View(medicine);
        }

        // Pharmacist Only: Update Stock POST
        [Authorize(Roles = "Pharmacist")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateStock(int id, int stockQuantity)
        {
            if (stockQuantity < 0)
            {
                TempData["Error"] = "Stock quantity cannot be negative.";
                return RedirectToAction("UpdateStock", new { id });
            }

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();

                string query = @"
                    UPDATE Medicines
                    SET StockQuantity = @StockQuantity
                    WHERE MedicineId = @MedicineId";

                using SqlCommand command =
                    new SqlCommand(query, connection);

                command.Parameters.AddWithValue("@MedicineId", id);
                command.Parameters.AddWithValue("@StockQuantity", stockQuantity);

                int rowsAffected = command.ExecuteNonQuery();

                if (rowsAffected == 0)
                    return NotFound();
            }

            return RedirectToAction("Index");
        }

        // Admin Only: Delete GET
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Delete(int id)
        {
            Medicine? medicine = null;

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();
                EnsureImageColumn(connection);

                string query = @"
                    SELECT MedicineId, Name, GenericName, Category,
                           UnitPrice, StockQuantity, ExpiryDate, ImageUrl
                    FROM Medicines
                    WHERE MedicineId = @MedicineId";

                using SqlCommand command =
                    new SqlCommand(query, connection);

                command.Parameters.AddWithValue("@MedicineId", id);

                using SqlDataReader reader = command.ExecuteReader();

                if (reader.Read())
                {
                    medicine = new Medicine
                    {
                        MedicineId = Convert.ToInt32(reader["MedicineId"]),
                        Name = reader["Name"].ToString()!,
                        GenericName = reader["GenericName"] == DBNull.Value
                            ? null : reader["GenericName"].ToString(),
                        Category = reader["Category"] == DBNull.Value
                            ? null : reader["Category"].ToString(),
                        UnitPrice = Convert.ToDecimal(reader["UnitPrice"]),
                        StockQuantity = Convert.ToInt32(reader["StockQuantity"]),
                        ExpiryDate = reader["ExpiryDate"] == DBNull.Value
                            ? null : Convert.ToDateTime(reader["ExpiryDate"]),
                        ImageUrl = reader["ImageUrl"] == DBNull.Value
                            ? null : reader["ImageUrl"].ToString()
                    };
                }
            }

            if (medicine == null)
                return NotFound();

            return View(medicine);
        }

        // Admin Only: Delete POST
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteConfirmed(int id)
        {
            using (SqlConnection connection = GetConnection())
            {
                connection.Open();

                string query = @"
                    DELETE FROM Medicines
                    WHERE MedicineId = @MedicineId";

                using SqlCommand command =
                    new SqlCommand(query, connection);

                command.Parameters.AddWithValue("@MedicineId", id);

                int rowsAffected = command.ExecuteNonQuery();

                if (rowsAffected == 0)
                    return NotFound();
            }

            return RedirectToAction("Index");
        }
    }
}
