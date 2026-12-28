
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);

// MVC Services
builder.Services.AddControllersWithViews();

// Authorization
builder.Services.AddAuthorization();

// Authentication
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme =
            CookieAuthenticationDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =
            CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/AccessDenied";

        options.Cookie.Name = "PharmacyAuthCookie";
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;

        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;
    })
    .AddCookie("ExternalCookie", options =>
    {
        options.Cookie.Name = "PharmacyExternalCookie";
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;

        options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
        options.SlidingExpiration = false;
    })
    .AddGoogle(options =>
    {
        options.ClientId =
            builder.Configuration["Google:ClientId"] ?? "";

        options.ClientSecret =
            builder.Configuration["Google:ClientSecret"] ?? "";

        options.SignInScheme = "ExternalCookie";
    });

var app = builder.Build();

// HTTP Request Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();

app.UseAuthorization();

// Default MVC Route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// DATABASE CONNECTION AND ADMIN CREATION
using (var scope = app.Services.CreateScope())
{
    var configuration =
        scope.ServiceProvider.GetRequiredService<IConfiguration>();

    var connectionString =
        configuration.GetConnectionString("Default");

    using var connection =
        new SqlConnection(connectionString);

    try
    {
        await connection.OpenAsync();

        Console.WriteLine("Database Connected Successfully!");

        // ADMIN INFORMATION
        const string adminEmail = "admin@gmail.com";
        const string adminPassword = "Admin123";
        const string adminName = "System Administrator";
        const string adminRole = "Admin";

        // CHECK EXISTING ADMIN
        using var checkCommand = new SqlCommand(
            "SELECT Role FROM Users WHERE Username = @Email",
            connection);

        checkCommand.Parameters.AddWithValue(
            "@Email", adminEmail);

        var existingRole =
            await checkCommand.ExecuteScalarAsync();

        if (existingRole == null ||
            existingRole == DBNull.Value)
        {
            // HASH PASSWORD
            const int saltSize = 16;
            const int keySize = 32;
            const int iterations = 100_000;

            var salt =
                RandomNumberGenerator.GetBytes(saltSize);

            var key = Rfc2898DeriveBytes.Pbkdf2(
                adminPassword,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                keySize);

            var passwordHash =
                $"v1.{iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";

            // CREATE ADMIN
            using var insertCommand = new SqlCommand(
                @"INSERT INTO Users
                (FullName, Username, PasswordHash, Role)
                VALUES (@Name, @Email, @PasswordHash, @Role)",
                connection);

            insertCommand.Parameters.AddWithValue(
                "@Name", adminName);

            insertCommand.Parameters.AddWithValue(
                "@Email", adminEmail);

            insertCommand.Parameters.AddWithValue(
                "@PasswordHash", passwordHash);

            insertCommand.Parameters.AddWithValue(
                "@Role", adminRole);

            await insertCommand.ExecuteNonQueryAsync();

            Console.WriteLine("Default Admin Created Successfully!");
        }
        else if (existingRole.ToString() == "Admin")
        {
            Console.WriteLine("Admin Account Already Exists!");
        }
        else
        {
            Console.WriteLine(
                "Warning: admin@gmail.com already exists with another role. No changes made.");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine(
            "Database/Admin Setup Error: " + ex.Message);
    }
}

app.Run();
