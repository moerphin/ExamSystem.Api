using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ExamSystem.Tests;

/// <summary>
/// Minden teszt saját, ideiglenes SQLite adatbázissal indítja az API-t (demo adatokkal).
/// Demo felhasználók: superadmin@ / teacher@ / student@system.local, jelszó: passw0rd.
/// </summary>
public abstract class ApiTestBase : IDisposable
{
    protected const string Password = "passw0rd";
    protected const string SuperAdminEmail = "superadmin@system.local";
    protected const string TeacherEmail = "teacher@system.local";
    protected const string StudentEmail = "student@system.local";
    protected const int DemoExamId = 1;

    private readonly string _dbPath;
    protected readonly WebApplicationFactory<Program> Factory;

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Belépési kéréskorlát a tesztben (percenként).</summary>
    protected virtual int LoginRateLimit => 100_000;

    protected ApiTestBase()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"examsystem-test-{Guid.NewGuid():N}.db");

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath};Pooling=False");
            builder.UseSetting("Jwt:Key", "integration-test-key-that-is-long-enough-1234567890");
            builder.UseSetting("Seed:DemoData", "true");
            builder.UseSetting("Seed:DemoPassword", Password);
            // a tesztek sokszor jelentkeznek be; a korlátot külön teszt ellenőrzi
            builder.UseSetting("RateLimit:LoginPerMinute", LoginRateLimit.ToString());
        });
    }

    protected HttpClient Anonymous() => Factory.CreateClient();

    protected async Task<HttpClient> LoginAsync(string email, string password = Password)
    {
        var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return client;
    }

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"HTTP {(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    protected static async Task EnsureOkAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"HTTP {(int)response.StatusCode}: {text}");
    }

    /// <summary>Létrehoz egy felhasználót a superadminnal, és visszaadja az azonosítóját.</summary>
    protected async Task<int> CreateUserAsync(string role, string email, object? extra = null)
    {
        var sa = await LoginAsync(SuperAdminEmail);
        var payload = new Dictionary<string, object?>
        {
            ["name"] = $"Teszt {role}",
            ["email"] = email,
            ["password"] = Password
        };
        if (extra != null)
        {
            foreach (var prop in extra.GetType().GetProperties())
                payload[prop.Name] = prop.GetValue(extra);
        }

        var body = await ReadJsonAsync(await sa.PostAsJsonAsync($"/api/user/create-{role}", payload));
        return body.GetProperty("id").GetInt32();
    }

    public void Dispose()
    {
        Factory.Dispose();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try { File.Delete(_dbPath + suffix); } catch (IOException) { }
        }
        GC.SuppressFinalize(this);
    }
}
