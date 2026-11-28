using System.Net;
using System.Net.Http.Json;

namespace ExamSystem.Tests;

/// <summary>A felmérésben talált jogosultsági hibák regressziós tesztjei.</summary>
public class SecurityTests : ApiTestBase
{
    [Fact]
    public async Task Student_cannot_change_another_students_password()
    {
        var otherStudentId = await CreateUserAsync("student", "other@system.local");
        var student = await LoginAsync(StudentEmail);

        var response = await student.PostAsJsonAsync("/api/user/change-password",
            new { userId = otherStudentId, newPassword = "hijacked123" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Changing_own_password_requires_current_password()
    {
        var student = await LoginAsync(StudentEmail);
        var me = await ReadJsonAsync(await student.GetAsync("/api/user/me"));
        var myId = me.GetProperty("id").GetInt32();

        var withoutCurrent = await student.PostAsJsonAsync("/api/user/change-password",
            new { userId = myId, newPassword = "newpassw0rd" });
        Assert.Equal(HttpStatusCode.BadRequest, withoutCurrent.StatusCode);

        await EnsureOkAsync(await student.PostAsJsonAsync("/api/user/change-password",
            new { userId = myId, newPassword = "newpassw0rd", currentPassword = Password }));

        await LoginAsync(StudentEmail, "newpassw0rd");
    }

    [Fact]
    public async Task Admin_cannot_promote_anyone_or_self_to_superadmin()
    {
        var adminId = await CreateUserAsync("admin", "admin2@system.local");
        var admin = await LoginAsync("admin2@system.local");

        var self = await admin.PostAsJsonAsync("/api/user/change-role", new { userId = adminId, newRole = "superadmin" });
        Assert.Equal(HttpStatusCode.Forbidden, self.StatusCode);

        var students = await ReadJsonAsync(await admin.GetAsync("/api/user/list?role=student"));
        var studentId = students.GetProperty("items")[0].GetProperty("id").GetInt32();
        var other = await admin.PostAsJsonAsync("/api/user/change-role", new { userId = studentId, newRole = "superadmin" });
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
    }

    [Fact]
    public async Task Teacher_outside_scope_cannot_touch_exam_questions_or_attempts()
    {
        // Új tanár egység és tantárgy nélkül → a demo vizsga nincs a hatókörében
        await CreateUserAsync("teacher", "outsider@system.local");
        var outsider = await LoginAsync("outsider@system.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync($"/api/exam/{DemoExamId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync($"/api/question/exam/{DemoExamId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync($"/api/examattempt/exam/{DemoExamId}/attempts")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.DeleteAsync("/api/question/1")).StatusCode);

        var create = await outsider.PostAsJsonAsync("/api/question/create",
            new { examId = DemoExamId, text = "Betolakodó kérdés", questionType = "essay", maxPoints = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);

        var list = await ReadJsonAsync(await outsider.GetAsync("/api/exam/list"));
        Assert.Equal(0, list.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Student_from_another_class_cannot_start_exam()
    {
        await CreateUserAsync("student", "stranger@system.local"); // nincs osztálya
        var stranger = await LoginAsync("stranger@system.local");

        var response = await stranger.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var available = await ReadJsonAsync(await stranger.GetAsync("/api/exam/available"));
        Assert.Equal(0, available.GetArrayLength());
    }

    [Fact]
    public async Task Student_cannot_see_questions_before_starting_and_never_sees_correct_answers()
    {
        var student = await LoginAsync(StudentEmail);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync($"/api/question/exam/{DemoExamId}")).StatusCode);

        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId }));
        var questions = await ReadJsonAsync(await student.GetAsync($"/api/question/exam/{DemoExamId}"));

        foreach (var q in questions.GetProperty("items").EnumerateArray())
            Assert.False(q.TryGetProperty("correctAnswer", out _));
    }

    [Fact]
    public async Task Permission_denied_is_403_not_401()
    {
        var student = await LoginAsync(StudentEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/exam/list")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous().GetAsync("/api/exam/list")).StatusCode);
    }

    [Fact]
    public async Task Inactive_registered_student_cannot_log_in_until_activated_by_teacher()
    {
        var anon = Anonymous();
        var register = await anon.PostAsJsonAsync("/api/auth/register-student",
            new { name = "Új Diák", email = "New.Student@Example.com", password = "longenough1" });
        var studentId = (await ReadJsonAsync(register)).GetProperty("studentId").GetInt32();

        var login = await anon.PostAsJsonAsync("/api/auth/login", new { email = "new.student@example.com", password = "longenough1" });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);

        // A demo tanár besorolja a saját osztályába (10.A = 1), majd aktiválja
        var teacher = await LoginAsync(TeacherEmail);
        await EnsureOkAsync(await teacher.PostAsJsonAsync("/api/user/assign-organization", new { userId = studentId, organizationUnitId = 1 }));
        await EnsureOkAsync(await teacher.PostAsJsonAsync("/api/user/change-active", new { userId = studentId, isActive = true }));

        await LoginAsync("NEW.student@example.com", "longenough1");
    }

    [Fact]
    public async Task Deactivated_user_token_stops_working_immediately()
    {
        var student = await LoginAsync(StudentEmail);
        var me = await ReadJsonAsync(await student.GetAsync("/api/user/me"));
        var studentId = me.GetProperty("id").GetInt32();

        var teacher = await LoginAsync(TeacherEmail);
        await EnsureOkAsync(await teacher.PostAsJsonAsync("/api/user/change-active", new { userId = studentId, isActive = false }));

        Assert.Equal(HttpStatusCode.Unauthorized, (await student.GetAsync("/api/user/me")).StatusCode);
    }

    [Fact]
    public async Task Role_change_invalidates_old_token()
    {
        var teacherId = await CreateUserAsync("teacher", "demoted@system.local");
        var demoted = await LoginAsync("demoted@system.local");
        Assert.Equal(HttpStatusCode.OK, (await demoted.GetAsync("/api/exam/list")).StatusCode);

        var sa = await LoginAsync(SuperAdminEmail);
        await EnsureOkAsync(await sa.PostAsJsonAsync("/api/user/change-role", new { userId = teacherId, newRole = "student" }));

        Assert.Equal(HttpStatusCode.Unauthorized, (await demoted.GetAsync("/api/exam/list")).StatusCode);
    }

    [Fact]
    public async Task Demoted_teacher_loses_class_assignments_and_promoted_student_keeps_class()
    {
        var sa = await LoginAsync(SuperAdminEmail);
        var teacherId = await CreateUserAsync("teacher", "t2@system.local",
            new { organizationUnitIds = new[] { 1 }, subjectIds = new[] { 1 } });
        var studentId = await CreateUserAsync("student", "s2@system.local", new { organizationUnitId = 2 });

        await EnsureOkAsync(await sa.PostAsJsonAsync("/api/user/change-role", new { userId = teacherId, newRole = "student" }));
        await EnsureOkAsync(await sa.PostAsJsonAsync("/api/user/change-role", new { userId = studentId, newRole = "teacher" }));

        var users = await ReadJsonAsync(await sa.GetAsync("/api/user/list?pageSize=100"));
        var byId = users.GetProperty("items").EnumerateArray().ToDictionary(u => u.GetProperty("id").GetInt32());

        var demoted = byId[teacherId];
        Assert.Equal(0, demoted.GetProperty("organizationUnits").GetArrayLength());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, demoted.GetProperty("primaryOU").ValueKind);

        var promoted = byId[studentId];
        Assert.Equal(System.Text.Json.JsonValueKind.Null, promoted.GetProperty("primaryOU").ValueKind);
        Assert.Equal(2, promoted.GetProperty("organizationUnits")[0].GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Registration_validates_input_and_rejects_duplicate_email()
    {
        var anon = Anonymous();

        var invalid = await anon.PostAsJsonAsync("/api/auth/register-student", new { name = "", email = "nem-email", password = "123" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var duplicate = await anon.PostAsJsonAsync("/api/auth/register-student",
            new { name = "Másolat", email = " STUDENT@system.local ", password = "longenough1" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }
}
