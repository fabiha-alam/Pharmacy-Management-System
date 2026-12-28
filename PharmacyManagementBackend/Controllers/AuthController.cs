
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PharmacyManagementBackend.Models;

namespace PharmacyManagementBackend.Controllers
{
    public class AuthController : Controller
    {
        private readonly string _connectionString;

        private const string ExternalCookie = "ExternalCookie";

        private static readonly string[] AllowedRoles =
        {
            "Admin",
            "Pharmacist",
            "Customer",
            "Cashier"
        };

        private static readonly string[] RegistrationRoles =
        {
            "Pharmacist",
            "Customer",
            "Cashier"
        };

        public AuthController(IConfiguration configuration)
        {
            _connectionString =
                configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException(
                    "Connection string not found.");
        }

        // LOGIN PAGE
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login()
        {
            return View(new LoginViewModel());
        }

        // LOGIN
        [AllowAnonymous]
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
                        @"SELECT PasswordHash, Role
                          FROM Users
                          WHERE Username = @u",
                        conn);

                    cmd.Parameters.AddWithValue("@u", email);

                    using var reader = await cmd.ExecuteReaderAsync();

                    if (!await reader.ReadAsync())
                    {
                        ViewBag.Error = "Invalid email or password.";
                        return View(model);
                    }

                    storedHash = reader.GetString(0);

                    role = reader.IsDBNull(1)
                        ? ""
                        : reader.GetString(1);
                }

                if (!VerifyPassword(model.Password, storedHash))
                {
                    ViewBag.Error = "Invalid email or password.";
                    return View(model);
                }

                if (!AllowedRoles.Contains(role))
                {
                    ViewBag.Error = "Your account has an invalid role.";
                    return View(model);
                }

                await SignInLocalAsync(email, role);

                TempData["Success"] = "Login Successful!";

                return RedirectToRoleDashboard(role);
            }
            catch (SqlException)
            {
                ViewBag.Error = "Database error. Please try again.";
                return View(model);
            }
        }

        // ROLE-BASED DASHBOARD REDIRECT
        private IActionResult RedirectToRoleDashboard(string role)
        {
            switch (role)
            {
                case "Admin":
                case "Pharmacist":
                case "Cashier":
                case "Customer":
                    return RedirectToAction("Dashboard", "Home");

                default:
                    return RedirectToAction("Login", "Auth");
            }
        }

        // SIGNUP PAGE
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Signup()
        {
            return View(new SignupViewModel());
        }

        // SIGNUP
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Signup(SignupViewModel model)
        {
            if (!RegistrationRoles.Contains(model.Role))
            {
                ModelState.AddModelError(
                    "Role",
                    "Please select a valid role.");
            }

            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim();
            var fullName = model.Name.Trim();
            var selectedRole = model.Role;

            if (email.Length > 50)
            {
                ViewBag.Error =
                    "Email must be 50 characters or fewer.";

                return View(model);
            }

            try
            {
                using var conn = new SqlConnection(_connectionString);

                await conn.OpenAsync();

                using (var check = new SqlCommand(
                    "SELECT COUNT(1) FROM Users WHERE Username = @u",
                    conn))
                {
                    check.Parameters.AddWithValue("@u", email);

                    var count = Convert.ToInt32(
                        await check.ExecuteScalarAsync());

                    if (count > 0)
                    {
                        ViewBag.Error =
                            "This email is already registered.";

                        return View(model);
                    }
                }

                using var insert = new SqlCommand(
                    @"INSERT INTO Users
                    (FullName, Username, PasswordHash, Role)
                    VALUES (@n, @u, @p, @r)",
                    conn);

                insert.Parameters.AddWithValue("@n", fullName);
                insert.Parameters.AddWithValue("@u", email);
                insert.Parameters.AddWithValue(
                    "@p", HashPassword(model.Password));
                insert.Parameters.AddWithValue("@r", selectedRole);

                await insert.ExecuteNonQueryAsync();

                TempData["Success"] =
                    "Signup Successful! Please login.";

                return RedirectToAction("Login", "Auth");
            }
            catch (SqlException ex)
                when (ex.Number == 2627 || ex.Number == 2601)
            {
                ViewBag.Error =
                    "This email is already registered.";

                return View(model);
            }
            catch (SqlException)
            {
                ViewBag.Error =
                    "Database error. Please try again.";

                return View(model);
            }
        }

        // ACCESS DENIED
        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // GOOGLE LOGIN
        [AllowAnonymous]
        [HttpGet]
        public IActionResult GoogleLogin()
        {
            var props = new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(GoogleCallback))
            };

            return Challenge(
                props,
                GoogleDefaults.AuthenticationScheme);
        }

        // FACEBOOK LOGIN
        [AllowAnonymous]
        [HttpGet]
        public IActionResult FacebookLogin()
        {
            var props = new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(FacebookCallback))
            };

            return Challenge(
                props,
                FacebookDefaults.AuthenticationScheme);
        }

        // GOOGLE CALLBACK
        [AllowAnonymous]
        [HttpGet]
        public Task<IActionResult> GoogleCallback()
        {
            return HandleExternalCallbackAsync();
        }

        // FACEBOOK CALLBACK
        [AllowAnonymous]
        [HttpGet]
        public Task<IActionResult> FacebookCallback()
        {
            return HandleExternalCallbackAsync();
        }

        // HANDLE GOOGLE / FACEBOOK CALLBACK
        private async Task<IActionResult> HandleExternalCallbackAsync()
        {
            var result =
                await HttpContext.AuthenticateAsync(ExternalCookie);

            if (!result.Succeeded ||
                result.Principal == null)
            {
                TempData["Error"] =
                    "External login failed. Please try again.";

                return RedirectToAction(nameof(Login));
            }

            var email =
                result.Principal.FindFirstValue(ClaimTypes.Email);

            var name =
                result.Principal.FindFirstValue(ClaimTypes.Name)
                ?? "External User";

            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["Error"] =
                    "Email could not be received from your account.";

                await HttpContext.SignOutAsync(ExternalCookie);

                return RedirectToAction(nameof(Login));
            }

            email = email.Trim();

            var verified =
                result.Principal.FindFirstValue("email_verified")
                ?? result.Principal.FindFirstValue(
                    "urn:google:email_verified");

            if (verified != null &&
                verified.Equals(
                    "false",
                    StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "Your email is not verified.";

                await HttpContext.SignOutAsync(ExternalCookie);

                return RedirectToAction(nameof(Login));
            }

            try
            {
                using var conn =
                    new SqlConnection(_connectionString);

                await conn.OpenAsync();

                using var cmd = new SqlCommand(
                    "SELECT Role FROM Users WHERE Username = @u",
                    conn);

                cmd.Parameters.AddWithValue("@u", email);

                var roleObj = await cmd.ExecuteScalarAsync();

                // EXISTING USER
                if (roleObj != null &&
                    roleObj != DBNull.Value)
                {
                    string role = roleObj.ToString() ?? "";

                    if (!AllowedRoles.Contains(role))
                    {
                        TempData["Error"] =
                            "Your account has an invalid role.";

                        await HttpContext.SignOutAsync(ExternalCookie);

                        return RedirectToAction(nameof(Login));
                    }

                    await HttpContext.SignOutAsync(ExternalCookie);

                    await SignInLocalAsync(email, role);

                    TempData["Success"] = "Login Successful!";

                    return RedirectToRoleDashboard(role);
                }

                // NEW USER: ROLE SELECTION
                return RedirectToAction(nameof(RoleSelection));
            }
            catch (SqlException)
            {
                TempData["Error"] =
                    "Database error. Please try again.";

                await HttpContext.SignOutAsync(ExternalCookie);

                return RedirectToAction(nameof(Login));
            }
        }

        // NEW EXTERNAL USER ROLE SELECTION
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> RoleSelection()
        {
            var result =
                await HttpContext.AuthenticateAsync(ExternalCookie);

            if (!result.Succeeded ||
                result.Principal == null)
            {
                TempData["Error"] =
                    "Please login with Google first.";

                return RedirectToAction(nameof(Login));
            }

            return View();
        }

        // COMPLETE EXTERNAL REGISTRATION
        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteExternalRegistration(
            string Role)
        {
            if (!RegistrationRoles.Contains(Role))
            {
                ViewBag.Error = "Please select a valid role.";
                return View("RoleSelection");
            }

            var result =
                await HttpContext.AuthenticateAsync(ExternalCookie);

            if (!result.Succeeded ||
                result.Principal == null)
            {
                TempData["Error"] =
                    "Your registration session expired. Please login again.";

                return RedirectToAction(nameof(Login));
            }

            var email =
                result.Principal.FindFirstValue(ClaimTypes.Email);

            var name =
                result.Principal.FindFirstValue(ClaimTypes.Name)
                ?? "External User";

            if (string.IsNullOrWhiteSpace(email))
            {
                await HttpContext.SignOutAsync(ExternalCookie);

                TempData["Error"] =
                    "Email could not be received.";

                return RedirectToAction(nameof(Login));
            }

            email = email.Trim();

            if (email.Length > 50)
            {
                ViewBag.Error =
                    "Email must be 50 characters or fewer.";

                return View("RoleSelection");
            }

            try
            {
                using var conn =
                    new SqlConnection(_connectionString);

                await conn.OpenAsync();

                using var check = new SqlCommand(
                    "SELECT Role FROM Users WHERE Username = @u",
                    conn);

                check.Parameters.AddWithValue("@u", email);

                var existingRole =
                    await check.ExecuteScalarAsync();

                string selectedRole;

                if (existingRole != null &&
                    existingRole != DBNull.Value)
                {
                    selectedRole = existingRole.ToString() ?? "";

                    if (!AllowedRoles.Contains(selectedRole))
                    {
                        ViewBag.Error =
                            "Your account has an invalid role.";

                        return View("RoleSelection");
                    }
                }
                else
                {
                    using var insert = new SqlCommand(
                        @"INSERT INTO Users
                        (FullName, Username, PasswordHash, Role)
                        VALUES (@n, @u, @p, @r)",
                        conn);

                    insert.Parameters.AddWithValue("@n", name);
                    insert.Parameters.AddWithValue("@u", email);

                    insert.Parameters.AddWithValue(
                        "@p",
                        HashPassword(Guid.NewGuid().ToString("N")));

                    insert.Parameters.AddWithValue("@r", Role);

                    await insert.ExecuteNonQueryAsync();

                    selectedRole = Role;
                }

                await HttpContext.SignOutAsync(ExternalCookie);

                await SignInLocalAsync(email, selectedRole);

                TempData["Success"] =
                    "Registration completed successfully!";

                return RedirectToRoleDashboard(selectedRole);
            }
            catch (SqlException)
            {
                ViewBag.Error =
                    "Registration failed. Please try again.";

                return View("RoleSelection");
            }
        }

        // COOKIE AUTHENTICATION WITH USER ID
        private async Task SignInLocalAsync(
            string email,
            string role)
        {
            int userId;

            using (var conn = new SqlConnection(_connectionString))
            {
                await conn.OpenAsync();

                using var cmd = new SqlCommand(
                    "SELECT UserId FROM Users WHERE Username = @u",
                    conn);

                cmd.Parameters.AddWithValue("@u", email);

                var result = await cmd.ExecuteScalarAsync();

                if (result == null || result == DBNull.Value)
                {
                    throw new InvalidOperationException(
                        "User ID could not be found.");
                }

                userId = Convert.ToInt32(result);
            }

            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId.ToString()),

                new Claim(ClaimTypes.Name, email),

                new Claim(ClaimTypes.Email, email),

                new Claim(ClaimTypes.Role, role)
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = true
                });
        }

        // LOGOUT
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            TempData["Success"] = "Logged Out Successfully!";

            return RedirectToAction("Login", "Auth");
        }

        // PASSWORD HASHING
        private const int SaltSize = 16;
        private const int KeySize = 32;
        private const int Iterations = 100_000;

        private static string HashPassword(string password)
        {
            var salt =
                RandomNumberGenerator.GetBytes(SaltSize);

            var key = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                KeySize);

            return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
        }

        // PASSWORD VERIFICATION
        private static bool VerifyPassword(
            string password,
            string stored)
        {
            var parts = stored.Split('.');

            if (parts.Length != 4 ||
                parts[0] != "v1" ||
                !int.TryParse(parts[1], out var iterations) ||
                iterations <= 0)
            {
                return false;
            }

            try
            {
                var salt =
                    Convert.FromBase64String(parts[2]);

                var expected =
                    Convert.FromBase64String(parts[3]);

                var actual = Rfc2898DeriveBytes.Pbkdf2(
                    password,
                    salt,
                    iterations,
                    HashAlgorithmName.SHA256,
                    expected.Length);

                return CryptographicOperations.FixedTimeEquals(
                    actual,
                    expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
