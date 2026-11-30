using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using ExamSystem.Api.Data;
using ExamSystem.Api.Services;
using ExamSystem.Api.Utils;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration.Memory;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

// Ékezetek és keretes üzenetek helyes megjelenítése a Windows-konzolon
Console.OutputEncoding = Encoding.UTF8;

// Elfelejtett superadmin-jelszó: ExamSystem.exe --reset-superadmin-password
// (a kapcsolót kivesszük az argumentumok közül, mert érték nélkül a konfiguráció nem értelmezné)
const string ResetSuperAdminFlag = "--reset-superadmin-password";
var resetSuperAdmin = args.Any(a => a.Equals(ResetSuperAdminFlag, StringComparison.OrdinalIgnoreCase));
args = args.Where(a => !a.Equals(ResetSuperAdminFlag, StringComparison.OrdinalIgnoreCase)).ToArray();

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------
// Alapbeállítások (legalacsonyabb prioritás).
// A hordozható exe mellett nincs appsettings.json, ezért minden kötelező érték itt is megvan.
// Felülírható: appsettings.json, ExamSystem.settings.json (az exe mellett), környezeti változó, parancssor.
// ---------------------------------------------------------
builder.Configuration.Sources.Insert(0, new MemoryConfigurationSource
{
    InitialData = new Dictionary<string, string?>
    {
        ["ConnectionStrings:Default"] = "Data Source=exam.db",
        ["Jwt:Issuer"] = "ExamSystem",
        ["Jwt:Audience"] = "ExamSystemUsers",
        ["Seed:DemoData"] = "false",
        ["RateLimit:LoginPerMinute"] = "10",
        ["RateLimit:RegisterPerMinute"] = "20",
        ["Logging:LogLevel:Default"] = "Information",
        ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning",
        ["Logging:LogLevel:Microsoft.EntityFrameworkCore"] = "Warning",
        ["Logging:LogLevel:Microsoft.Hosting.Lifetime"] = "Information"
    }
});

// Opcionális beállítófájl az exe mellett
builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "ExamSystem.settings.json"), optional: true);

// Adatkönyvtár: fejlesztésben a projektmappa, egyébként az exe mappája (hordozható)
var dataDirectory = builder.Configuration["DataDirectory"]
    ?? (builder.Environment.IsDevelopment() ? builder.Environment.ContentRootPath : AppContext.BaseDirectory);
Directory.CreateDirectory(dataDirectory);

// Ha nincs megadva cím, a megszokott porton figyelünk
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]))
    builder.WebHost.UseUrls("http://localhost:5293");

// A szöveges üzenetekben lévő {OrganizationUnit} stb. helyőrzők az aktuális megnevezésre cserélődnek
builder.Services.AddControllers(options => options.Filters.Add<TermsResultFilter>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---------------------------------------------------------
// CORS – csak ha a frontendet KÜLÖN originről nyitod meg (a beépített frontendhez nem kell).
// Fejlesztés alatt, ha nincs megadva semmi, minden origin engedélyezett.
// ---------------------------------------------------------
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        if (allowedOrigins.Length > 0)
            policy.WithOrigins(allowedOrigins);
        else if (builder.Environment.IsDevelopment())
            policy.AllowAnyOrigin();

        policy.AllowAnyMethod().AllowAnyHeader();
    });
});

// ---------------------------------------------------------
// DB (SQLite) – a relatív útvonal az adatkönyvtárhoz képest értendő
// ---------------------------------------------------------
var connectionString = new SqliteConnectionStringBuilder(builder.Configuration.GetConnectionString("Default"));
if (!string.IsNullOrEmpty(connectionString.DataSource) &&
    connectionString.DataSource != ":memory:" &&
    !Path.IsPathRooted(connectionString.DataSource))
{
    connectionString.DataSource = Path.Combine(dataDirectory, connectionString.DataSource);
}
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString.ToString()));

// ---------------------------------------------------------
// JWT
// Sorrend: Jwt:Key beállítás (user-secrets / környezeti változó) → jwt.key fájl az adatkönyvtárban
// → ha egyik sincs: új véletlen kulcs generálása és mentése jwt.key-be (így újraindítás után is érvényes marad).
// ---------------------------------------------------------
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    var keyFile = Path.Combine(dataDirectory, "jwt.key");
    if (File.Exists(keyFile))
    {
        jwtKey = File.ReadAllText(keyFile).Trim();
    }
    else
    {
        jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        File.WriteAllText(keyFile, jwtKey);
    }

    // A JwtService ugyanezt a kulcsot olvassa a konfigurációból
    builder.Configuration["Jwt:Key"] = jwtKey;
}
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("A 'Jwt:Key' túl rövid, legalább 32 bájt kell.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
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
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        // A token 12 óráig érvényes; ha közben a felhasználót letiltották, törölték vagy megváltozott
        // a szerepköre, a régi token azonnal érvénytelen legyen.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal!;
                if (!int.TryParse(principal.FindFirst("UserId")?.Value, out var userId))
                {
                    context.Fail("Érvénytelen token.");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var user = await db.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.IsActive, u.Role })
                    .FirstOrDefaultAsync();

                var tokenRole = principal.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
                if (user == null || !user.IsActive || !string.Equals(user.Role, tokenRole, StringComparison.OrdinalIgnoreCase))
                    context.Fail("A fiók le van tiltva vagy megváltozott, jelentkezz be újra.");
            }
        };
    });
builder.Services.AddAuthorization();

// ---------------------------------------------------------
// Jelszópróbálgatás és tömeges regisztráció elleni védelem
// ---------------------------------------------------------
// Belépés: a LoginThrottle csak a sikertelen próbálkozásokat számolja (Services/LoginThrottle.cs).
// Regisztráció: IP-címenként percenként legfeljebb RegisterPerMinute kérés (spam ellen).
builder.Services.AddSingleton<LoginThrottle>();
var registerPerMinute = Math.Max(1, builder.Configuration.GetValue("RateLimit:RegisterPerMinute", 20));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("register", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "ismeretlen",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = registerPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync("Túl sok próbálkozás. Várj egy percet, majd próbáld újra.", token);
    };
});

builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<AccessService>();

var app = builder.Build();

// Egységes hibakezelés: a hiányzó/érvénytelen azonosító 401, minden más 500 (részletek nélkül)
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (UnauthorizedAccessException ex) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsync(ex.Message);
    }
    catch (Exception ex) when (!context.Response.HasStarted)
    {
        app.Logger.LogError(ex, "Nem kezelt hiba: {Path}", context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsync("Váratlan szerverhiba történt.");
    }
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// HTTPS-átirányítás csak kérésre (a hordozható exe sima http-n fut a helyi gépen)
if (app.Configuration.GetValue<bool>("Https:Redirect"))
    app.UseHttpsRedirection();

// ---------------------------------------------------------
// Beépített frontend (a binárisba ágyazott ExamSystem.WebUI): http://localhost:5293/
// ---------------------------------------------------------
var webUi = new ManifestEmbeddedFileProvider(typeof(Program).Assembly, "WebUI");
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = webUi });
app.UseStaticFiles(new StaticFileOptions { FileProvider = webUi });

app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// A beágyazott frontend ugyanazon az originen éri el az API-t
app.MapGet("/js/config.js", () => Results.Text("window.EXAMSYSTEM_API_BASE = '/api';", "application/javascript"))
    .ExcludeFromDescription();

// Migrációk futtatása és kezdeti adatok
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    DbSeeder.Seed(db, app.Configuration, app.Environment, app.Logger);

    if (resetSuperAdmin)
    {
        // Csak a jelszót állítjuk vissza, a szerver nem indul el
        DbSeeder.ResetSuperAdminPassword(db, app.Configuration);
        return;
    }
}

// Hordozható módban (Production) induláskor kiírjuk a címet és megnyitjuk a böngészőt
if (app.Environment.IsProduction())
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var url = (app.Urls.FirstOrDefault() ?? "http://localhost:5293")
            .Replace("://0.0.0.0", "://localhost").Replace("://[::]", "://localhost").Replace("://+", "://localhost");

        Console.WriteLine();
        Console.WriteLine("  ExamSystem fut:  " + url);
        Console.WriteLine("  Adatok helye:    " + dataDirectory);
        Console.WriteLine("  Leállítás:       zárd be ezt az ablakot (vagy Ctrl+C)");
        Console.WriteLine();

        if (app.Configuration.GetValue("OpenBrowser", true))
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                app.Logger.LogWarning("Nem sikerült megnyitni a böngészőt: {Message}", ex.Message);
            }
        }
    });
}

app.Run();

// Az integrációs tesztek (WebApplicationFactory) miatt publikus
public partial class Program { }
