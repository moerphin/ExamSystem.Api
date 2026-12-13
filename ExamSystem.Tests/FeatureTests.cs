using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExamSystem.Api.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExamSystem.Tests;

/// <summary>Megnevezések, export, törlés, keresés, inaktiválás, jelszó-visszaállítás.</summary>
public class FeatureTests : ApiTestBase
{
    [Fact]
    public async Task Superadmin_switches_terminology_for_everyone()
    {
        var anon = Anonymous();
        var school = await ReadJsonAsync(await anon.GetAsync("/api/settings/terminology"));
        Assert.Equal(1, school.GetProperty("environment").GetInt32());
        Assert.Equal("Osztály", school.GetProperty("terms").GetProperty("OrganizationUnit").GetString());
        Assert.Equal("Diákok", school.GetProperty("terms").GetProperty("StudentPlural").GetString());

        var sa = await LoginAsync(SuperAdminEmail);
        await ReadJsonAsync(await sa.PutAsJsonAsync("/api/settings/environment", new { environment = 2 }));

        var company = await ReadJsonAsync(await anon.GetAsync("/api/settings/terminology"));
        Assert.Equal("Részleg", company.GetProperty("terms").GetProperty("OrganizationUnit").GetString());
        Assert.Equal("Oktató", company.GetProperty("terms").GetProperty("Teacher").GetString());

        // egyedi megnevezés
        await ReadJsonAsync(await sa.PutAsJsonAsync("/api/settings/terminology", new { envId = 2, key = "Student", value = "Résztvevő" }));
        var custom = await ReadJsonAsync(await anon.GetAsync("/api/settings/terminology"));
        Assert.Equal("Résztvevő", custom.GetProperty("terms").GetProperty("Student").GetString());
    }

    [Fact]
    public async Task Login_info_shows_demo_accounts_only_when_they_exist()
    {
        // a tesztkörnyezet demo adatokkal fut
        var info = await ReadJsonAsync(await Anonymous().GetAsync("/api/settings/login-info"));
        Assert.True(info.GetProperty("demoData").GetBoolean());
        Assert.False(info.GetProperty("firstRun").GetBoolean());
        Assert.Contains(info.GetProperty("demoAccounts").EnumerateArray(),
            a => a.GetProperty("email").GetString() == "teacher@system.local");
    }

    [Fact]
    public async Task Server_messages_use_current_terminology()
    {
        var sa = await LoginAsync(SuperAdminEmail);
        var school = await sa.PostAsJsonAsync("/api/organizationunit/create", new { name = "10.A" });
        Assert.Equal("Már létezik ilyen nevű osztály.", await school.Content.ReadAsStringAsync());

        await ReadJsonAsync(await sa.PutAsJsonAsync("/api/settings/environment", new { environment = 2 }));
        var company = await sa.PostAsJsonAsync("/api/organizationunit/create", new { name = "10.A" });
        Assert.Equal("Már létezik ilyen nevű részleg.", await company.Content.ReadAsStringAsync());

        var notFound = await sa.PostAsJsonAsync("/api/subject/update", new { id = 999, name = "X" });
        Assert.Equal("Témakör nem található.", await notFound.Content.ReadAsStringAsync());

        // objektumválasz üzenete is: { message, id }
        var created = await ReadJsonAsync(await sa.PostAsJsonAsync("/api/user/create-student",
            new { name = "Terms Teszt", email = "terms.teszt@example.com", password = "jelszo123" }));
        Assert.Equal("Tanuló létrehozva.", created.GetProperty("message").GetString());
        Assert.True(created.GetProperty("id").GetInt32() > 0);
    }

    [Fact]
    public async Task Only_superadmin_can_change_terminology()
    {
        await CreateUserAsync("admin", "admin3@system.local");
        var admin = await LoginAsync("admin3@system.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync("/api/settings/environment", new { environment = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync("/api/settings/terminology", new { envId = 1, key = "Student", value = "X" })).StatusCode);

        var sa = await LoginAsync(SuperAdminEmail);
        Assert.Equal(HttpStatusCode.BadRequest, (await sa.PutAsJsonAsync("/api/settings/terminology", new { envId = 1, key = "Nemletezo", value = "X" })).StatusCode);
    }

    [Fact]
    public async Task Inactive_class_or_subject_hides_exam_from_students()
    {
        var student = await LoginAsync(StudentEmail);
        Assert.Equal(1, (await ReadJsonAsync(await student.GetAsync("/api/exam/available"))).GetArrayLength());

        var sa = await LoginAsync(SuperAdminEmail);
        await ReadJsonAsync(await sa.PostAsJsonAsync("/api/subject/change-active", new { id = 1, isActive = false }));

        Assert.Equal(0, (await ReadJsonAsync(await student.GetAsync("/api/exam/available"))).GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId })).StatusCode);
    }

    [Fact]
    public async Task Deactivating_a_running_exam_still_lets_started_students_save_and_submit()
    {
        var student = await LoginAsync(StudentEmail);
        var attemptId = (await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId })))
            .GetProperty("id").GetInt32();

        var teacher = await LoginAsync(TeacherEmail);
        await ReadJsonAsync(await teacher.PostAsJsonAsync("/api/exam/change-active", new { id = DemoExamId, isActive = false }));

        var questions = await ReadJsonAsync(await student.GetAsync($"/api/question/exam/{DemoExamId}"));
        var questionId = questions.GetProperty("items")[0].GetProperty("id").GetInt32();

        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit-answer",
            new { examAttemptId = attemptId, questionId, responseText = "4" }));
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit", new { examAttemptId = attemptId }));
    }

    [Fact]
    public async Task Results_export_is_excel_friendly_csv()
    {
        var student = await LoginAsync(StudentEmail);
        var attemptId = (await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId })))
            .GetProperty("id").GetInt32();
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit", new { examAttemptId = attemptId }));

        var teacher = await LoginAsync(TeacherEmail);
        var response = await teacher.GetAsync($"/api/examattempt/exam/{DemoExamId}/export");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);

        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray()); // UTF-8 BOM

        var lines = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3)
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("Diák;Email;Állapot", lines[0]);
        Assert.Contains("1. kérdés (1 p)", lines[0]);
        Assert.StartsWith("Kis Pista;student@system.local;", lines[1]);

        await CreateUserAsync("teacher", "outsider2@system.local");
        var outsider = await LoginAsync("outsider2@system.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync($"/api/examattempt/exam/{DemoExamId}/export")).StatusCode);
    }

    [Fact]
    public async Task Users_without_history_can_be_deleted_others_must_be_disabled()
    {
        var sa = await LoginAsync(SuperAdminEmail);
        var freshId = await CreateUserAsync("student", "fresh@system.local");
        await ReadJsonAsync(await sa.DeleteAsync($"/api/user/{freshId}"));
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous().PostAsJsonAsync("/api/auth/login", new { email = "fresh@system.local", password = Password })).StatusCode);

        // a demo tanár hozta létre a vizsgát → nem törölhető
        var users = await ReadJsonAsync(await sa.GetAsync("/api/user/list?role=teacher"));
        var teacherId = users.GetProperty("items")[0].GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Conflict, (await sa.DeleteAsync($"/api/user/{teacherId}")).StatusCode);

        // admin nem törölhet admint, senki önmagát
        var adminId = await CreateUserAsync("admin", "admin4@system.local");
        var otherAdminId = await CreateUserAsync("admin", "admin5@system.local");
        var admin = await LoginAsync("admin4@system.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.DeleteAsync($"/api/user/{otherAdminId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.DeleteAsync($"/api/user/{adminId}")).StatusCode);
    }

    [Fact]
    public async Task User_list_supports_search_and_paging()
    {
        for (var i = 0; i < 25; i++)
            await CreateUserAsync("student", $"bulk{i:00}@system.local");

        var sa = await LoginAsync(SuperAdminEmail);
        var page2 = await ReadJsonAsync(await sa.GetAsync("/api/user/list?role=student&page=2&pageSize=20"));
        Assert.Equal(26, page2.GetProperty("totalCount").GetInt32());
        Assert.Equal(6, page2.GetProperty("items").GetArrayLength());

        var search = await ReadJsonAsync(await sa.GetAsync("/api/user/list?q=bulk07"));
        Assert.Equal(1, search.GetProperty("totalCount").GetInt32());

        var byName = await ReadJsonAsync(await sa.GetAsync("/api/user/list?q=kis%20pista"));
        Assert.Equal(1, byName.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Forgotten_superadmin_password_can_be_reset_offline()
    {
        await LoginAsync(SuperAdminEmail); // az alkalmazás elindul, az adatbázis létrejön

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:SuperAdminPassword"] = "UjJelszo2026" })
            .Build();

        Assert.True(DbSeeder.ResetSuperAdminPassword(db, config));

        await LoginAsync(SuperAdminEmail, "UjJelszo2026");
        var old = await Anonymous().PostAsJsonAsync("/api/auth/login", new { email = SuperAdminEmail, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, old.StatusCode);
    }
}

/// <summary>Belépési kéréskorlát (alacsony limittel).</summary>
public class RateLimitTests : ApiTestBase
{
    protected override int LoginRateLimit => 3;

    [Fact]
    public async Task Too_many_login_attempts_are_rejected()
    {
        var anon = Anonymous();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            codes.Add((await anon.PostAsJsonAsync("/api/auth/login", new { email = SuperAdminEmail, password = "rossz" })).StatusCode);

        Assert.Equal(new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized,
                             HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests }, codes);
    }

    [Fact]
    public async Task Successful_logins_are_not_limited_so_a_whole_class_can_log_in()
    {
        // ugyanarról az IP-ről 15 sikeres belépés (limit: 3 sikertelen / perc)
        for (var i = 0; i < 15; i++)
            await LoginAsync(StudentEmail);
    }

    [Fact]
    public async Task Blocking_one_account_does_not_block_others_from_same_ip()
    {
        var anon = Anonymous();
        for (var i = 0; i < 4; i++)
            await anon.PostAsJsonAsync("/api/auth/login", new { email = StudentEmail, password = "rossz" });

        var blocked = await anon.PostAsJsonAsync("/api/auth/login", new { email = StudentEmail, password = Password });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode); // a helyes jelszó sem segít, amíg tart a blokk

        await LoginAsync(TeacherEmail); // másik fiók ugyanarról az IP-ről működik
    }
}
