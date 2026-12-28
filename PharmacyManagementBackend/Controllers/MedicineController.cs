
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    [Authorize]
    public class MedicineController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;

        public MedicineController(
            IConfiguration configuration,
            IWebHostEnvironment environment)
        {
            _configuration = configuration;
            _environment = environment;
        }

        private SqlConnection GetConnection()
        {
            string connectionString =
                _configuration.GetConnectionString("Default")!;

            return new SqlConnection(connectionString);
        }

        // Ensure ImageUrl column exists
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

        // Get upload folder
        private string GetUploadFolder()
        {
            string webRoot = _environment.WebRootPath
                ?? Path.Combine(_environment.ContentRootPath, "wwwroot");

            string folder = Path.Combine(
                webRoot, "uploads", "medicines");

            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            return folder;
        }

        // Save uploaded image
        private string? SaveImage(IFormFile? imageFile)
        {
            if (imageFile == null || imageFile.Length == 0)
                return null;

            if (imageFile.Length > 5 * 1024 * 1024)
            {
                ModelState.AddModelError(
                    "ImageFile",
                    "Image size cannot exceed 5 MB.");

                return null;
            }

            string extension =
                Path.GetExtension(imageFile.FileName).ToLowerInvariant();

            string[] allowedExtensions =
            {
                ".jpg", ".jpeg", ".png", ".webp"
            };

            if (!Array.Exists(
                allowedExtensions,
                ext => ext == extension))
            {
                ModelState.AddModelError(
                    "ImageFile",
                    "Only JPG, JPEG, PNG and WEBP images are allowed.");

                return null;
            }

            string fileName =
                Guid.NewGuid().ToString("N") + extension;

            string filePath = Path.Combine(
                GetUploadFolder(), fileName);

            using (FileStream stream = new FileStream(
                filePath, FileMode.Create))
            {
                imageFile.CopyTo(stream);
            }

            return "/uploads/medicines/" + fileName;
        }

        // Delete uploaded image safely
        private void DeleteImage(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return;

            if (!imageUrl.StartsWith(
                "/uploads/medicines/",
                StringComparison.OrdinalIgnoreCase))
                return;

            string fileName = Path.GetFileName(imageUrl);

            string filePath = Path.Combine(
                GetUploadFolder(), fileName);

            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }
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

                command.Parameters.Add(
                    "@Search", SqlDbType.NVarChar, 100).Value =
                    string.IsNullOrWhiteSpace(search)
                        ? DBNull.Value
                        : search.Trim();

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
        public IActionResult Create(
            Medicine medicine,
            IFormFile? imageFile)
        {
            if (!ModelState.IsValid)
                return View(medicine);

            string? imagePath = SaveImage(imageFile);

            if (!ModelState.IsValid)
                return View(medicine);

            medicine.ImageUrl = imagePath;

            try
            {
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

                    command.Parameters.AddWithValue(
                        "@Name", medicine.Name);

                    command.Parameters.AddWithValue(
                        "@GenericName",
                        (object?)medicine.GenericName ?? DBNull.Value);

                    command.Parameters.AddWithValue(
                        "@Category",
                        (object?)medicine.Category ?? DBNull.Value);

                    command.Parameters.AddWithValue(
                        "@UnitPrice", medicine.UnitPrice);

                    command.Parameters.AddWithValue(
                        "@StockQuantity", medicine.StockQuantity);

                    command.Parameters.AddWithValue(
                        "@ExpiryDate",
                        (object?)medicine.ExpiryDate ?? DBNull.Value);

                    command.Parameters.AddWithValue(
                        "@ImageUrl",
                        (object?)medicine.ImageUrl ?? DBNull.Value);

                    command.ExecuteNonQuery();
                }
            }
            catch
            {
                DeleteImage(imagePath);
                throw;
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
        public IActionResult Edit(
            Medicine medicine,
            IFormFile? imageFile)
        {
            if (!ModelState.IsValid)
                return View(medicine);

            string? oldImage = null;

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();
                EnsureImageColumn(connection);

                string selectQuery = @"
                    SELECT ImageUrl
                    FROM Medicines
                    WHERE MedicineId = @MedicineId";

                using SqlCommand selectCommand =
                    new SqlCommand(selectQuery, connection);

                selectCommand.Parameters.AddWithValue(
                    "@MedicineId", medicine.MedicineId);

                object? result = selectCommand.ExecuteScalar();

                if (result == null || result == DBNull.Value)
                    return NotFound();

                oldImage = result.ToString();

                // Keep previous image if no new image is selected
                medicine.ImageUrl = oldImage;

                string? newImage = SaveImage(imageFile);

                if (!ModelState.IsValid)
                    return View(medicine);

                if (!string.IsNullOrWhiteSpace(newImage))
                {
                    medicine.ImageUrl = newImage;
                }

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

                command.Parameters.AddWithValue(
                    "@MedicineId", medicine.MedicineId);

                command.Parameters.AddWithValue(
                    "@Name", medicine.Name);

                command.Parameters.AddWithValue(
                    "@GenericName",
                    (object?)medicine.GenericName ?? DBNull.Value);

                command.Parameters.AddWithValue(
                    "@Category",
                    (object?)medicine.Category ?? DBNull.Value);

                command.Parameters.AddWithValue(
                    "@UnitPrice", medicine.UnitPrice);

                command.Parameters.AddWithValue(
                    "@StockQuantity", medicine.StockQuantity);

                command.Parameters.AddWithValue(
                    "@ExpiryDate",
                    (object?)medicine.ExpiryDate ?? DBNull.Value);

                command.Parameters.AddWithValue(
                    "@ImageUrl",
                    (object?)medicine.ImageUrl ?? DBNull.Value);

                try
                {
                    int rowsAffected = command.ExecuteNonQuery();

                    if (rowsAffected == 0)
                    {
                        DeleteImage(medicine.ImageUrl);
                        return NotFound();
                    }
                }
                catch
                {
                    if (medicine.ImageUrl != oldImage)
                        DeleteImage(medicine.ImageUrl);

                    throw;
                }

                // Delete previous image only after successful update
                if (medicine.ImageUrl != oldImage)
                {
                    DeleteImage(oldImage);
                }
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
                TempData["Error"] =
                    "Stock quantity cannot be negative.";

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
                command.Parameters.AddWithValue(
                    "@StockQuantity", stockQuantity);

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
            string? imageUrl = null;

            using (SqlConnection connection = GetConnection())
            {
                connection.Open();
                EnsureImageColumn(connection);

                string selectQuery = @"
                    SELECT ImageUrl
                    FROM Medicines
                    WHERE MedicineId = @MedicineId";

                using SqlCommand selectCommand =
                    new SqlCommand(selectQuery, connection);

                selectCommand.Parameters.AddWithValue(
                    "@MedicineId", id);

                object? result = selectCommand.ExecuteScalar();

                if (result == null)
                    return NotFound();

                imageUrl = result == DBNull.Value
                    ? null
                    : result.ToString();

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

            DeleteImage(imageUrl);

            return RedirectToAction("Index");
        }
    }
}
