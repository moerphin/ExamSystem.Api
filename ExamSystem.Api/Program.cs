using System.Text;
using ExamSystem.Api.Data;
using ExamSystem.Api.Services;
using ExamSystem.Api.Utils;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---------------------------------------------------------
// CORS
// Az engedélyezett origin-ek a "Cors:AllowedOrigins" beállításból jönnek.
// Fejlesztés alatt, ha nincs megadva semmi, minden origin engedélyezett
// (pl. ha a WebUI-t file://-ból vagy Live Serverről nyitod meg).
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
// DB (SQLite)
// ---------------------------------------------------------
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

// ---------------------------------------------------------
// JWT
// A kulcs NINCS a repóban. Fejlesztéshez:
//   dotnet user-secrets set "Jwt:Key" "<legalább 32 karakteres véletlen szöveg>"
// Élesben: Jwt__Key környezeti változó.
// ---------------------------------------------------------
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "Hiányzik vagy túl rövid a 'Jwt:Key' beállítás (legalább 32 bájt kell). " +
        "Fejlesztéshez: dotnet user-secrets set \"Jwt:Key\" \"<véletlen szöveg>\" az ExamSystem.Api mappában.");
}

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
    });
builder.Services.AddAuthorization();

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

if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Migrációk futtatása és kezdeti adatok
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    DbSeeder.Seed(db, app.Configuration, app.Environment, app.Logger);
}

app.Run();

// Az integrációs tesztek (WebApplicationFactory) miatt publikus
public partial class Program { }
