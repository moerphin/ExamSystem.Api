using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ExamSystem.Tests;

/// <summary>Első indítás demo adatok nélkül: csak a superadmin létezik, demo fiókot nem szabad mutatni.</summary>
public class FirstRunTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"examsystem-firstrun-{Guid.NewGuid():N}.db");
    private readonly WebApplicationFactory<Program> _factory;

    public FirstRunTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath};Pooling=False");
            b.UseSetting("Jwt:Key", "integration-test-key-that-is-long-enough-1234567890");
            b.UseSetting("Seed:DemoData", "false");
            b.UseSetting("Seed:SuperAdminPassword", "ElsoJelszo123");
        });
    }

    [Fact]
    public async Task Clean_start_has_only_superadmin_and_no_demo_hint()
    {
        var client = _factory.CreateClient();
        var info = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/settings/login-info");

        Assert.False(info.GetProperty("demoData").GetBoolean());
        Assert.True(info.GetProperty("firstRun").GetBoolean());
        Assert.Equal("superadmin@system.local", info.GetProperty("superAdminEmail").GetString());

        var demoLogin = await client.PostAsJsonAsync("/api/auth/login", new { email = "teacher@system.local", password = "passw0rd" });
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, demoLogin.StatusCode);

        var saLogin = await client.PostAsJsonAsync("/api/auth/login", new { email = "superadmin@system.local", password = "ElsoJelszo123" });
        Assert.Equal(System.Net.HttpStatusCode.OK, saLogin.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try { File.Delete(_dbPath + suffix); } catch (IOException) { }
        }
        GC.SuppressFinalize(this);
    }
}
