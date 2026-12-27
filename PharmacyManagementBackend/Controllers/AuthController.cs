using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    public class AuthController : Controller
    {
        private readonly string _connectionString;
        private readonly string _frontendUrl;

        public AuthController(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException("Connection string 'Default' not found.");
            _frontendUrl = configuration["FrontendUrl"] ?? "http://localhost:3000/";
        }

        [HttpGet]
        public IActionResult Login() => View(new LoginViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            try
            {
                var email = model.Email.Trim();
                string storedHash;
                string role;

                using (var conn = new SqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    using var cmd = new SqlCommand(
                        "SELECT PasswordHash, Role FROM Users WHERE Email = @u", conn);
                    cmd.Parameters.AddWithValue("@u", email);

                    using var reader = await cmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync())
                    {
                        ViewBag.Error = "Invalid email or password.";
                        return View(model);
                    }

                    storedHash = reader.GetString(0);
                    role = NormalizeRole(reader.IsDBNull(1) ? null : reader.GetString(1)) ?? "Cashier";
                }

                if (!VerifyPassword(model.Password, storedHash))
                {
                    ViewBag.Error = "Invalid email or password.";
                    return View(model);
                }

                var selectedRole = NormalizeRole(model.Role);
                if (selectedRole == null)
                {
                    ViewBag.Error = "Select a valid role.";
                    return View(model);
                }
                if (!string.Equals(role, selectedRole, StringComparison.OrdinalIgnoreCase))
                {
                    ViewBag.Error = "The selected role does not match this account.";
                    return View(model);
                }

                await SignInLocalAsync(email, role);
                return Redirect($"{_frontendUrl.TrimEnd('/')}/dashboard?login=success");
            }
            catch (SqlException)
            {
                ViewBag.Error = "Database error. Please try again.";
                return View(model);
            }
        }

        [HttpGet]
        public IActionResult GoogleLogin()
        {
            var props = new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(GoogleCallback))
            };
            return Challenge(props, GoogleDefaults.AuthenticationScheme);
        }

        [HttpGet]
        public IActionResult FacebookLogin()
        {
            var props = new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(FacebookCallback))
            };
            return Challenge(props, FacebookDefaults.AuthenticationScheme);
        }

        [HttpGet]
        public Task<IActionResult> FacebookCallback() =>
            HandleExternalCallbackAsync(FacebookDefaults.AuthenticationScheme, "Facebook User");

        [HttpGet]
        public Task<IActionResult> GoogleCallback() =>
            HandleExternalCallbackAsync(GoogleDefaults.AuthenticationScheme, "Google User");

        private async Task<IActionResult> HandleExternalCallbackAsync(string providerScheme, string fallbackName)
        {
            var result = await HttpContext.AuthenticateAsync(providerScheme);

            if (!result.Succeeded || result.Principal == null)
                return RedirectToAction(nameof(Login));

            var email = result.Principal.FindFirstValue(ClaimTypes.Email);
            var name = result.Principal.FindFirstValue(ClaimTypes.Name) ?? fallbackName;

            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(Login));

            // Google sends email_verified; if present and false, reject.
            var verified = result.Principal.FindFirstValue("email_verified");
            if (verified != null && verified.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Your email is not verified with the provider.";
                return RedirectToAction(nameof(Login));
            }

            email = email.Trim();
            const string defaultRole = "Cashier";

            try
            {
                using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();

                using var cmd = new SqlCommand(
                    "SELECT Role FROM Users WHERE Email = @u", conn);
                cmd.Parameters.AddWithValue("@u", email);

                var roleObj = await cmd.ExecuteScalarAsync();
                var userExists = roleObj != null;
                var role = NormalizeRole(roleObj == null || roleObj == DBNull.Value ? null : (string)roleObj) ?? defaultRole;

                if (!userExists)
                {
                    using var insertCmd = new SqlCommand(
                        "INSERT INTO Users (FullName, Email, PasswordHash, Role) " +
                        "VALUES (@n, @u, @p, @r)", conn);
                    insertCmd.Parameters.AddWithValue("@n", name);
                    insertCmd.Parameters.AddWithValue("@u", email);
                    insertCmd.Parameters.AddWithValue("@p", HashPassword(Guid.NewGuid().ToString("N")));
                    insertCmd.Parameters.AddWithValue("@r", defaultRole);
                    await insertCmd.ExecuteNonQueryAsync();
                }

                await HttpContext.SignOutAsync(providerScheme);
                await SignInLocalAsync(email, role);
                return Redirect($"{_frontendUrl.TrimEnd('/')}/dashboard?login=success");
            }
            catch (SqlException)
            {
                TempData["Error"] = "Database error. Please try again.";
                return RedirectToAction(nameof(Login));
            }
        }

        private async Task SignInLocalAsync(string email, string role)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, email),
                new(ClaimTypes.Email, email),
                new(ClaimTypes.Role, role)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = true });
        }

        [HttpGet]
        public IActionResult Signup() => View(new SignupViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Signup(SignupViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim();

            if (email.Length > 50)
            {
                ViewBag.Error = "Email must be 50 characters or fewer.";
                return View(model);
            }

            try
            {
                using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();

                using (var check = new SqlCommand(
                    "SELECT COUNT(1) FROM Users WHERE Email = @u", conn))
                {
                    check.Parameters.AddWithValue("@u", email);
                    if ((int)(await check.ExecuteScalarAsync())! > 0)
                    {
                        ViewBag.Error = "This email is already registered.";
                        return View(model);
                    }
                }

                using var insert = new SqlCommand(
                    "INSERT INTO Users (FullName, Email, PasswordHash, Role) " +
                    "VALUES (@n, @u, @p, @r)", conn);
                var signupRole = NormalizeRole(model.Role) ?? "Cashier";
                insert.Parameters.AddWithValue("@n", model.Name.Trim());
                insert.Parameters.AddWithValue("@u", email);
                insert.Parameters.AddWithValue("@p", HashPassword(model.Password));
                insert.Parameters.AddWithValue("@r", signupRole);
                await insert.ExecuteNonQueryAsync();

                TempData["Success"] = "Account created successfully.";
                return Redirect($"{_frontendUrl.TrimEnd('/')}/login?signup=success");
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                // Unique index violation: someone registered the same email at the same time.
                ViewBag.Error = "This email is already registered.";
                return View(model);
            }
            catch (SqlException)
            {
                ViewBag.Error = "Database error. Please try again.";
                return View(model);
            }
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        // ---- Password hashing: PBKDF2 with random salt ----
        // Stored format: v1.<iterations>.<saltBase64>.<hashBase64>

        private const int SaltSize = 16;
        private const int KeySize = 32;
        private const int Iterations = 100_000;

        private static string? NormalizeRole(string? role)
        {
            if (string.Equals(role, "Manager", StringComparison.OrdinalIgnoreCase))
                return "Manager";
            if (string.Equals(role, "Pharmacist", StringComparison.OrdinalIgnoreCase))
                return "Pharmacist";
            if (string.Equals(role, "Cashier", StringComparison.OrdinalIgnoreCase))
                return "Cashier";
            return null;
        }

        private static string HashPassword(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var key = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
            return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
        }

        private static bool VerifyPassword(string password, string stored)
        {
            var parts = stored.Split('.');
            if (parts.Length != 4 || parts[0] != "v1" || !int.TryParse(parts[1], out var iterations))
                return false;

            try
            {
                var salt = Convert.FromBase64String(parts[2]);
                var expected = Convert.FromBase64String(parts[3]);
                var actual = Rfc2898DeriveBytes.Pbkdf2(
                    password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}