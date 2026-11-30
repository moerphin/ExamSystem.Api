using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ExamSystem.Tests;

/// <summary>Osztály és tantárgy hozzárendelésének visszavonása.</summary>
public class UnassignTests : ApiTestBase
{
    private static async Task<JsonElement> UserByEmailAsync(HttpClient client, string email)
    {
        var list = await ReadJsonAsync(await client.GetAsync($"/api/user/list?q={Uri.EscapeDataString(email)}"));
        return list.GetProperty("items").EnumerateArray().Single(u => u.GetProperty("email").GetString() == email);
    }

    [Fact]
    public async Task Admin_can_remove_class_and_subject_from_teacher()
    {
        var sa = await LoginAsync(SuperAdminEmail);
        var teacherId = await CreateUserAsync("teacher", "t9@system.local",
            new { organizationUnitIds = new[] { 1, 2 }, subjectIds = new[] { 1, 2 } });

        await EnsureOkAsync(await sa.PostAsJsonAsync("/api/user/unassign-organization", new { userId = teacherId, organizationUnitId = 2 }));
        await EnsureOkAsync(await sa.PostAsJsonAsync("/api/user/unassign-subject", new { userId = teacherId, subjectId = 2 }));

        var teacher = await UserByEmailAsync(sa, "t9@system.local");
        Assert.Equal(new[] { 1 }, teacher.GetProperty("organizationUnits").EnumerateArray().Select(o => o.GetProperty("id").GetInt32()));
        Assert.Equal(new[] { 1 }, teacher.GetProperty("subjects").EnumerateArray().Select(s => s.GetProperty("id").GetInt32()));

        // a tanár a levett egységhez már nem fér hozzá
        var t9 = await LoginAsync("t9@system.local");
        var start = DateTime.UtcNow.AddHours(1);
        var create = await t9.PostAsJsonAsync("/api/exam/create", new
        {
            name = "X", subjectId = 1, organizationUnitId = 2, startTime = start, endTime = start.AddHours(1), isActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Removing_unassigned_item_returns_not_found()
    {
        var sa = await LoginAsync(SuperAdminEmail);
        var teacherId = await CreateUserAsync("teacher", "t10@system.local");
        var response = await sa.PostAsJsonAsync("/api/user/unassign-subject", new { userId = teacherId, subjectId = 1 });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("A felhasználóhoz nincs hozzárendelve ez: tantárgy.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Teacher_can_remove_own_class_and_subject_from_own_student_only()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var sa = await LoginAsync(SuperAdminEmail);
        var student = await UserByEmailAsync(sa, StudentEmail);
        var studentId = student.GetProperty("id").GetInt32();

        // más tanár osztályát / tantárgyát nem veheti le (a demo tanár: 10.A + Matematika)
        await EnsureOkAsync(await sa.PostAsJsonAsync("/api/user/assign-subject", new { userId = studentId, subjectId = 2 }));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await teacher.PostAsJsonAsync("/api/user/unassign-subject", new { userId = studentId, subjectId = 2 })).StatusCode);

        // tanárt nem módosíthat
        var otherTeacherId = await CreateUserAsync("teacher", "t11@system.local", new { organizationUnitIds = new[] { 1 }, subjectIds = new[] { 1 } });
        Assert.Equal(HttpStatusCode.Forbidden,
            (await teacher.PostAsJsonAsync("/api/user/unassign-subject", new { userId = otherTeacherId, subjectId = 1 })).StatusCode);

        // saját tantárgy és osztály levehető a saját diákjáról
        await EnsureOkAsync(await teacher.PostAsJsonAsync("/api/user/unassign-subject", new { userId = studentId, subjectId = 1 }));
        await EnsureOkAsync(await teacher.PostAsJsonAsync("/api/user/unassign-organization", new { userId = studentId, organizationUnitId = 1 }));

        student = await UserByEmailAsync(sa, StudentEmail);
        Assert.Equal(JsonValueKind.Null, student.GetProperty("primaryOU").ValueKind);
        Assert.DoesNotContain(student.GetProperty("subjects").EnumerateArray(), s => s.GetProperty("id").GetInt32() == 1);

        // a besorolás nélküli diák már nem látja a vizsgát
        var s = await LoginAsync(StudentEmail);
        Assert.Equal(0, (await ReadJsonAsync(await s.GetAsync("/api/exam/available"))).GetArrayLength());
    }

    [Fact]
    public async Task Inactive_subject_can_still_be_removed()
    {
        var sa = await LoginAsync(SuperAdminEmail);
        var teacherId = await CreateUserAsync("teacher", "t12@system.local", new { subjectIds = new[] { 3 } });
        await ReadJsonAsync(await sa.PostAsJsonAsync("/api/subject/change-active", new { id = 3, isActive = false }));
        await EnsureOkAsync(await sa.PostAsJsonAsync("/api/user/unassign-subject", new { userId = teacherId, subjectId = 3 }));
    }
}
