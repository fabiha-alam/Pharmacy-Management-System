using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    public class AuthController : Controller
    {
        private readonly string _connectionString;

        public AuthController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException("Connection string 'Default' not found.");
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View(new LoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();

                using var cmd = new SqlCommand(
                    "SELECT PasswordHash FROM Users WHERE Username = @u", conn);
                cmd.Parameters.AddWithValue("@u", model.Email.Trim());

                var stored = cmd.ExecuteScalar() as string;

                if (stored == null || !VerifyPassword(model.Password, stored))
                {
                    ViewBag.Error = "Invalid email or password.";
                    return View(model);
                }

                ViewBag.Success = "Login successful.";
                return View(model);
            }
            catch (SqlException)
            {
                ViewBag.Error = "Database error. Please try again.";
                return View(model);
            }
        }

        [HttpGet]
        public IActionResult Signup()
        {
            return View(new SignupViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Signup(SignupViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();

            if (email.Length > 50)
            {
                ViewBag.Error = "Email must be 50 characters or fewer.";
                return View(model);
            }

            try
            {
                using var conn = new SqlConnection(_connectionString);
                conn.Open();

                using (var check = new SqlCommand(
                    "SELECT COUNT(1) FROM Users WHERE Username = @u", conn))
                {
                    check.Parameters.AddWithValue("@u", email);
                    if ((int)check.ExecuteScalar()! > 0)
                    {
                        ViewBag.Error = "This email is already registered.";
                        return View(model);
                    }
                }

                using var insert = new SqlCommand(
                    "INSERT INTO Users (FullName, Username, PasswordHash, Role) " +
                    "VALUES (@n, @u, @p, @r)", conn);
                insert.Parameters.AddWithValue("@n", model.Name.Trim());
                insert.Parameters.AddWithValue("@u", email);
                insert.Parameters.AddWithValue("@p", HashPassword(model.Password));
                insert.Parameters.AddWithValue("@r", "Cashier");
                insert.ExecuteNonQuery();

                ViewBag.Success = "Account created successfully.";
                return View(new SignupViewModel());
            }
            catch (SqlException)
            {
                ViewBag.Error = "Database error. Please try again.";
                return View(model);
            }
        }

        private static string HashPassword(string password)
        {
            const int iterations = 100000;
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, iterations, HashAlgorithmName.SHA256, 32);
            return $"pbkdf2${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }

        private static bool VerifyPassword(string password, string stored)
        {
            if (stored.StartsWith("pbkdf2$"))
            {
                var parts = stored.Split('$');
                if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations))
                {
                    return false;
                }

                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expected = Convert.FromBase64String(parts[3]);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                    password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }

            // পুরনো সাধারণ লেখা পাসওয়ার্ডের জন্য
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(stored));
        }
    }
}