using AllInOne.Models;
using AllInOne.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Ensure App_Data and required subfolders exist for converted outputs, uploads, keys & SQLite
var appDataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
var convertedDir = Path.Combine(appDataDir, "converted");
var uploadsDir = Path.Combine(appDataDir, "uploads");
var keysDir = Path.Combine(appDataDir, "keys");

Directory.CreateDirectory(appDataDir);
Directory.CreateDirectory(convertedDir);
Directory.CreateDirectory(uploadsDir);
Directory.CreateDirectory(keysDir);

// Persist OAuth state & cookie encryption keys across IIS worker recycles
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
    .SetApplicationName("AllInOne");

// 0. Global 100 MB Upload Limits (Kestrel + Multipart Forms)
builder.Services.Configure<KestrelServerOptions>(options =>
{
    options.Limits.MaxRequestBodySize = 104_857_600; // 100 MB
});

builder.Services.Configure<FormOptions>(options =>
{
    options.ValueLengthLimit = int.MaxValue;
    options.MultipartBodyLengthLimit = 104_857_600; // 100 MB
    options.MultipartHeadersLengthLimit = int.MaxValue;
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

// Forwarded headers configuration for reverse-proxy / shared IIS hosting (runasp.net)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// 1. Database Connection (PostgreSQL if configured for production, otherwise SQLite in App_Data)
var connStr = builder.Configuration.GetConnectionString("DefaultConnection");
var sqlitePath = Path.Combine(appDataDir, "allinone.db");
var sqliteConnStr = $"Data Source={sqlitePath}";

bool useSqliteFallback = string.IsNullOrWhiteSpace(connStr) ||
                         (!builder.Environment.IsDevelopment() &&
                          (connStr.Contains("localhost", StringComparison.OrdinalIgnoreCase) ||
                           connStr.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)));

if (useSqliteFallback)
{
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseSqlite(sqliteConnStr));
}
else
{
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(connStr));
}

// 2. Identity & Security Configuration
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o =>
{
    o.Password.RequiredLength = 6;
    o.Password.RequireDigit = true;
    o.Password.RequireLowercase = true;
    o.Password.RequireUppercase = true;
    o.User.RequireUniqueEmail = true;
    o.SignIn.RequireConfirmedAccount = false;
    o.SignIn.RequireConfirmedEmail = false;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// 3. Cookie Configuration (Compatible with reverse-proxy load balancers)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "AllInOneAuth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Lax;

    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
    options.ExpireTimeSpan = TimeSpan.FromHours(2);
    options.SlidingExpiration = true;
});

builder.Services.ConfigureExternalCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// 4. JWT & Optional Google Authentication
var jwtKey = builder.Configuration["Jwt:Key"] ?? "YourSuperSecretKeyHereAtLeast32CharactersLongForJWT!";
var authBuilder = builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
    options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
    };
});

var googleClientId = builder.Configuration["Authentication:Google:ClientId"]?.Trim();
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]?.Trim();
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    authBuilder.AddGoogle(o =>
    {
        o.ClientId = googleClientId;
        o.ClientSecret = googleClientSecret;
        o.SignInScheme = IdentityConstants.ExternalScheme;
        o.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.CorrelationCookie.SameSite = SameSiteMode.Lax;
        o.SaveTokens = true;
    });
}

// 5. Application Services
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<FileStorageService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<ConversionService>();
builder.Services.AddScoped<PdfResizeService>();
builder.Services.AddScoped<ImageResizeService>();
builder.Services.AddScoped<WordResizeService>();
builder.Services.AddScoped<VisitorService>();
builder.Services.AddScoped<PdfToImageService>();
builder.Services.AddScoped<ErpImageService>();
builder.Services.AddScoped<ImageToPdfService>();
builder.Services.AddScoped<ExcelPdfService>();
builder.Services.AddScoped<PptPdfService>();
builder.Services.AddSingleton<LibreOfficeRunner>();
builder.Services.AddSingleton<PdfHighQualityEnhancer>();
builder.Services.AddScoped<BgRemoveService>();

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<VisitorTrackingFilter>();
});

// 6. Session Configuration
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

app.UseForwardedHeaders();

// Normalize production host & HTTPS scheme so cookies and OAuth callbacks match
if (!app.Environment.IsDevelopment())
{
    app.Use((context, next) =>
    {
        if (context.Request.Host.Host.EndsWith("allinoneimagetools.runasp.net", StringComparison.OrdinalIgnoreCase))
        {
            context.Request.Scheme = "https";
            context.Request.Host = new HostString("allinoneimagetools.runasp.net");
        }
        return next();
    });
}

// 7. Safe Database Initialization (with SQLite runtime fallback if PostgreSQL fails)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        if (useSqliteFallback)
        {
            db.Database.EnsureCreated();
        }
        else if (db.Database.GetPendingMigrations().Any())
        {
            db.Database.Migrate();
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine("==================================================");
        Console.WriteLine("PRIMARY DATABASE INITIALIZATION FAILED — FALLING BACK TO SQLITE");
        Console.WriteLine($"Error: {ex.Message}");
        Console.WriteLine("==================================================");

        try
        {
            db.Database.GetDbConnection().ConnectionString = sqliteConnStr;
            db.Database.EnsureCreated();
        }
        catch (Exception fallbackEx)
        {
            Console.WriteLine($"SQLite fallback error: {fallbackEx.Message}");
        }
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();