using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ExamSystem.Tests;

/// <summary>Időkorlát, pótlás, pótidő, újranyitás, újraírás, tanári jelszó-visszaállítás, önregisztráció, javítás megtekintése.</summary>
public class AttemptManagementTests : ApiTestBase
{
    private async Task SetExamAsync(HttpClient client, DateTime start, DateTime end, int? durationMinutes, int id = DemoExamId)
    {
        await ReadJsonAsync(await client.PutAsJsonAsync("/api/exam/update", new
        {
            id, name = "Matematika 1. dolgozat", subjectId = 1, organizationUnitId = 1,
            startTime = start, endTime = end, isActive = true, durationMinutes
        }));
    }

    private async Task<int> StartAsync(HttpClient student, int examId = DemoExamId) =>
        (await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId }))).GetProperty("id").GetInt32();

    [Fact]
    public async Task Duration_limits_the_personal_deadline()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var now = DateTime.UtcNow;
        await SetExamAsync(teacher, now.AddMinutes(-5), now.AddDays(1), durationMinutes: 30);

        var student = await LoginAsync(StudentEmail);
        var start = await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId }));
        var deadline = start.GetProperty("deadline").GetDateTime();

        Assert.InRange(deadline, now.AddMinutes(29), now.AddMinutes(31));

        var details = await ReadJsonAsync(await student.GetAsync($"/api/examattempt/{start.GetProperty("id").GetInt32()}"));
        Assert.Equal(30, details.GetProperty("durationMinutes").GetInt32());
    }

    [Fact]
    public async Task Duration_never_exceeds_exam_end()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var now = DateTime.UtcNow;
        await SetExamAsync(teacher, now.AddMinutes(-5), now.AddMinutes(10), durationMinutes: 60);

        var student = await LoginAsync(StudentEmail);
        var deadline = (await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId })))
            .GetProperty("deadline").GetDateTime();
        Assert.InRange(deadline, now.AddMinutes(9), now.AddMinutes(11));
    }

    [Fact]
    public async Task Missing_students_and_makeup_after_exam_closed()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var now = DateTime.UtcNow;
        await SetExamAsync(teacher, now.AddDays(-2), now.AddDays(-1), durationMinutes: 20);

        var missing = await ReadJsonAsync(await teacher.GetAsync($"/api/examattempt/exam/{DemoExamId}/missing"));
        var studentId = missing.EnumerateArray().Single().GetProperty("id").GetInt32();

        var student = await LoginAsync(StudentEmail);
        Assert.Equal(HttpStatusCode.BadRequest, (await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId })).StatusCode);
        Assert.Equal(0, (await ReadJsonAsync(await student.GetAsync("/api/exam/available"))).GetArrayLength());

        // pótlás holnapig
        await ReadJsonAsync(await teacher.PostAsJsonAsync($"/api/examattempt/exam/{DemoExamId}/makeup",
            new { studentId, availableUntil = now.AddDays(1) }));
        var available = await ReadJsonAsync(await student.GetAsync("/api/exam/available"));
        Assert.Equal(1, available.GetArrayLength());
        Assert.NotEqual(JsonValueKind.Null, available[0].GetProperty("makeupUntil").ValueKind);

        var start = await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId }));
        // időkorlát a pótlásnál is érvényes
        Assert.InRange(start.GetProperty("deadline").GetDateTime(), now.AddMinutes(19), now.AddMinutes(21));

        // aki elkezdte, már nincs a hiányzók között
        Assert.Equal(0, (await ReadJsonAsync(await teacher.GetAsync($"/api/examattempt/exam/{DemoExamId}/missing"))).GetArrayLength());
    }

    [Fact]
    public async Task Makeup_can_be_revoked_and_requires_eligible_student()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var sa = await LoginAsync(SuperAdminEmail);
        var outsiderId = await CreateUserAsync("student", "s99@system.local", new { organizationUnitId = 2 });

        var bad = await teacher.PostAsJsonAsync($"/api/examattempt/exam/{DemoExamId}/makeup",
            new { studentId = outsiderId, availableUntil = DateTime.UtcNow.AddDays(1) });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var missing = await ReadJsonAsync(await teacher.GetAsync($"/api/examattempt/exam/{DemoExamId}/missing"));
        var studentId = missing.EnumerateArray().Single().GetProperty("id").GetInt32();
        await ReadJsonAsync(await teacher.PostAsJsonAsync($"/api/examattempt/exam/{DemoExamId}/makeup",
            new { studentId, availableUntil = DateTime.UtcNow.AddDays(1) }));
        await ReadJsonAsync(await teacher.DeleteAsync($"/api/examattempt/exam/{DemoExamId}/makeup/{studentId}"));
        Assert.Equal(HttpStatusCode.NotFound, (await teacher.DeleteAsync($"/api/examattempt/exam/{DemoExamId}/makeup/{studentId}")).StatusCode);
    }

    [Fact]
    public async Task Extra_time_extends_running_attempt()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var now = DateTime.UtcNow;
        await SetExamAsync(teacher, now.AddMinutes(-5), now.AddDays(1), durationMinutes: 30);

        var student = await LoginAsync(StudentEmail);
        var attemptId = await StartAsync(student);

        var extended = await ReadJsonAsync(await teacher.PostAsJsonAsync($"/api/examattempt/{attemptId}/extend", new { minutes = 15 }));
        Assert.InRange(extended.GetProperty("deadline").GetDateTime(), now.AddMinutes(44), now.AddMinutes(46));

        Assert.Equal(HttpStatusCode.BadRequest,
            (await teacher.PostAsJsonAsync($"/api/examattempt/{attemptId}/extend", new { minutes = 0 })).StatusCode);
    }

    [Fact]
    public async Task Reopen_keeps_answers_and_regrades_on_submit()
    {
        var student = await LoginAsync(StudentEmail);
        var attemptId = await StartAsync(student);
        var questions = await ReadJsonAsync(await student.GetAsync($"/api/question/exam/{DemoExamId}"));
        var q1 = questions.GetProperty("items")[0].GetProperty("id").GetInt32();
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit-answer", new { examAttemptId = attemptId, questionId = q1, responseText = "3" }));
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit", new { examAttemptId = attemptId }));

        var teacher = await LoginAsync(TeacherEmail);
        Assert.Equal(HttpStatusCode.Conflict,
            (await teacher.PostAsJsonAsync($"/api/examattempt/{attemptId}/extend", new { minutes = 10 })).StatusCode);
        await ReadJsonAsync(await teacher.PostAsJsonAsync($"/api/examattempt/{attemptId}/reopen", new { minutes = 20 }));

        var reopened = await ReadJsonAsync(await student.GetAsync($"/api/examattempt/{attemptId}"));
        Assert.Equal("in_progress", reopened.GetProperty("status").GetString());
        var answer = reopened.GetProperty("answers").EnumerateArray().Single(a => a.GetProperty("questionId").GetInt32() == q1);
        Assert.Equal("3", answer.GetProperty("responseText").GetString());

        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit-answer", new { examAttemptId = attemptId, questionId = q1, responseText = "4" }));
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit", new { examAttemptId = attemptId }));
        var final = await ReadJsonAsync(await teacher.GetAsync($"/api/examattempt/{attemptId}"));
        var points = final.GetProperty("answers").EnumerateArray().Single(a => a.GetProperty("questionId").GetInt32() == q1)
            .GetProperty("pointsAwarded").GetInt32();
        Assert.Equal(1, points); // az új válasz szerint pontozva
    }

    [Fact]
    public async Task Deleting_attempt_allows_retake()
    {
        var student = await LoginAsync(StudentEmail);
        var attemptId = await StartAsync(student);
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit", new { examAttemptId = attemptId }));
        Assert.Equal(HttpStatusCode.Conflict, (await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId })).StatusCode);

        var teacher = await LoginAsync(TeacherEmail);
        await ReadJsonAsync(await teacher.DeleteAsync($"/api/examattempt/{attemptId}"));

        var newId = await StartAsync(student);
        Assert.NotEqual(attemptId, newId);
    }

    [Fact]
    public async Task Outsider_teacher_cannot_manage_attempts()
    {
        var student = await LoginAsync(StudentEmail);
        var attemptId = await StartAsync(student);
        await CreateUserAsync("teacher", "outsider3@system.local");
        var outsider = await LoginAsync("outsider3@system.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync($"/api/examattempt/exam/{DemoExamId}/missing")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.PostAsJsonAsync($"/api/examattempt/{attemptId}/extend", new { minutes = 5 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.PostAsJsonAsync($"/api/examattempt/{attemptId}/reopen", new { minutes = 5 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.DeleteAsync($"/api/examattempt/{attemptId}")).StatusCode);
    }

    [Fact]
    public async Task Student_sees_feedback_and_correct_answers_only_after_exam_closed()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var student = await LoginAsync(StudentEmail);
        var attemptId = await StartAsync(student);
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit", new { examAttemptId = attemptId }));

        var essay = (await ReadJsonAsync(await teacher.GetAsync($"/api/examattempt/{attemptId}")))
            .GetProperty("answers").EnumerateArray().Single(a => a.GetProperty("questionType").GetString() == "essay");
        await ReadJsonAsync(await teacher.PostAsJsonAsync("/api/examattempt/grade-answer",
            new { answerId = essay.GetProperty("id").GetInt32(), points = 0, notes = "Nem válaszoltál." }));

        var during = await ReadJsonAsync(await student.GetAsync($"/api/examattempt/{attemptId}"));
        var answers = during.GetProperty("answers").EnumerateArray().ToList();
        Assert.Contains(answers, a => a.GetProperty("graderNotes").ValueKind == JsonValueKind.String);
        Assert.All(answers, a => Assert.Equal(JsonValueKind.Null, a.GetProperty("correctAnswer").ValueKind));

        // a vizsga lezárul → a helyes válasz is látszik
        var now = DateTime.UtcNow;
        await SetExamAsync(teacher, now.AddDays(-2), now.AddMinutes(-1), null);
        var after = await ReadJsonAsync(await student.GetAsync($"/api/examattempt/{attemptId}"));
        Assert.Contains(after.GetProperty("answers").EnumerateArray(), a => a.GetProperty("correctAnswer").GetString() == "4");
    }

    [Fact]
    public async Task Teacher_can_reset_own_students_password_only()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var sa = await LoginAsync(SuperAdminEmail);
        var list = await ReadJsonAsync(await sa.GetAsync("/api/user/list?role=student"));
        var ownId = list.GetProperty("items")[0].GetProperty("id").GetInt32();
        var otherId = await CreateUserAsync("student", "other7@system.local", new { organizationUnitId = 2 });

        await EnsureOkAsync(await teacher.PostAsJsonAsync("/api/user/change-password", new { userId = ownId, newPassword = "ujdiakjelszo1" }));
        await LoginAsync(StudentEmail, "ujdiakjelszo1");

        Assert.Equal(HttpStatusCode.Forbidden,
            (await teacher.PostAsJsonAsync("/api/user/change-password", new { userId = otherId, newPassword = "hacked12345" })).StatusCode);
    }

    [Fact]
    public async Task Self_registration_can_be_disabled_by_superadmin()
    {
        var anon = Anonymous();
        Assert.True((await ReadJsonAsync(await anon.GetAsync("/api/settings/login-info"))).GetProperty("selfRegistration").GetBoolean());

        await CreateUserAsync("admin", "admin8@system.local");
        var admin = await LoginAsync("admin8@system.local");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync("/api/settings/self-registration", new { enabled = false })).StatusCode);

        var sa = await LoginAsync(SuperAdminEmail);
        await ReadJsonAsync(await sa.PutAsJsonAsync("/api/settings/self-registration", new { enabled = false }));

        Assert.False((await ReadJsonAsync(await anon.GetAsync("/api/settings/login-info"))).GetProperty("selfRegistration").GetBoolean());
        var register = await anon.PostAsJsonAsync("/api/auth/register-student", new { name = "Teszt", email = "t@x.hu", password = "jelszo12345" });
        Assert.Equal(HttpStatusCode.Forbidden, register.StatusCode);
        Assert.Contains("ki van kapcsolva", await register.Content.ReadAsStringAsync());
        Assert.Contains("tanár", await register.Content.ReadAsStringAsync());
    }
}
