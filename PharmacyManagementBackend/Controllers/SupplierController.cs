using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    [Authorize(Roles = "Admin")]
    public class SupplierController : Controller
    {
        private readonly IConfiguration _configuration;

        public SupplierController(IConfiguration configuration)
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
            var suppliers = new List<Supplier>();

            using var con = GetConnection();
            using var cmd = new SqlCommand(
                @"SELECT SupplierId, CompanyName, ContactPerson,
                         Phone, Email, Address
                  FROM Suppliers ORDER BY CompanyName", con);

            con.Open();
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                suppliers.Add(new Supplier
                {
                    SupplierId = reader.GetInt32(0),
                    CompanyName = reader.GetString(1),
                    ContactPerson = reader.IsDBNull(2) ? null : reader.GetString(2),
                    Phone = reader.IsDBNull(3) ? null : reader.GetString(3),
                    Email = reader.IsDBNull(4) ? null : reader.GetString(4),
                    Address = reader.IsDBNull(5) ? null : reader.GetString(5)
                });
            }

            return View(suppliers);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Supplier supplier)
        {
            if (!ModelState.IsValid)
                return View(supplier);

            try
            {
                using var con = GetConnection();
                using var cmd = new SqlCommand(
                    @"INSERT INTO Suppliers
                      (CompanyName, ContactPerson, Phone, Email, Address)
                      VALUES
                      (@CompanyName, @ContactPerson, @Phone, @Email, @Address)", con);

                AddSupplierParameters(cmd, supplier);

                con.Open();
                cmd.ExecuteNonQuery();

                TempData["Success"] = "Supplier added successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(supplier);
            }
        }

        [HttpGet]
        public IActionResult Edit(int id)
        {
            var supplier = GetSupplier(id);

            if (supplier == null)
                return NotFound();

            return View(supplier);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Supplier supplier)
        {
            if (!ModelState.IsValid)
                return View(supplier);

            try
            {
                using var con = GetConnection();
                using var cmd = new SqlCommand(
                    @"UPDATE Suppliers SET
                      CompanyName=@CompanyName,
                      ContactPerson=@ContactPerson,
                      Phone=@Phone,
                      Email=@Email,
                      Address=@Address
                      WHERE SupplierId=@SupplierId", con);

                AddSupplierParameters(cmd, supplier);
                cmd.Parameters.AddWithValue("@SupplierId", supplier.SupplierId);

                con.Open();

                if (cmd.ExecuteNonQuery() == 0)
                    return NotFound();

                TempData["Success"] = "Supplier updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(supplier);
            }
        }

        [HttpGet]
        public IActionResult Details(int id)
        {
            var supplier = GetSupplier(id);

            if (supplier == null)
                return NotFound();

            return View(supplier);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            try
            {
                using var con = GetConnection();
                using var cmd = new SqlCommand(
                    "DELETE FROM Suppliers WHERE SupplierId=@id", con);

                cmd.Parameters.AddWithValue("@id", id);

                con.Open();
                cmd.ExecuteNonQuery();

                TempData["Success"] = "Supplier deleted successfully.";
            }
            catch (SqlException)
            {
                TempData["Error"] =
                    "This supplier has purchase records and cannot be deleted.";
            }

            return RedirectToAction(nameof(Index));
        }

        private Supplier? GetSupplier(int id)
        {
            using var con = GetConnection();
            using var cmd = new SqlCommand(
                @"SELECT SupplierId, CompanyName, ContactPerson,
                         Phone, Email, Address
                  FROM Suppliers WHERE SupplierId=@id", con);

            cmd.Parameters.AddWithValue("@id", id);

            con.Open();
            using var reader = cmd.ExecuteReader();

            if (!reader.Read())
                return null;

            return new Supplier
            {
                SupplierId = reader.GetInt32(0),
                CompanyName = reader.GetString(1),
                ContactPerson = reader.IsDBNull(2) ? null : reader.GetString(2),
                Phone = reader.IsDBNull(3) ? null : reader.GetString(3),
                Email = reader.IsDBNull(4) ? null : reader.GetString(4),
                Address = reader.IsDBNull(5) ? null : reader.GetString(5)
            };
        }

        private static void AddSupplierParameters(
            SqlCommand cmd, Supplier supplier)
        {
            cmd.Parameters.AddWithValue("@CompanyName", supplier.CompanyName);
            cmd.Parameters.AddWithValue("@ContactPerson",
                (object?)supplier.ContactPerson ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Phone",
                (object?)supplier.Phone ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Email",
                (object?)supplier.Email ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Address",
                (object?)supplier.Address ?? DBNull.Value);
        }
    }
}