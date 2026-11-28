using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ExamSystem.Tests;

/// <summary>A teljes vizsgafolyamat: indítás → válaszok → beadás (automatikus pontozás) → kézi javítás.</summary>
public class ExamFlowTests : ApiTestBase
{
    private static int QuestionId(JsonElement questions, string type, int nth = 0) =>
        questions.GetProperty("items").EnumerateArray()
            .Where(q => q.GetProperty("questionType").GetString() == type)
            .Skip(nth).First()
            .GetProperty("id").GetInt32();

    [Fact]
    public async Task Full_exam_flow_with_auto_and_manual_grading()
    {
        var student = await LoginAsync(StudentEmail);
        var teacher = await LoginAsync(TeacherEmail);

        var available = await ReadJsonAsync(await student.GetAsync("/api/exam/available"));
        Assert.Equal(DemoExamId, available[0].GetProperty("id").GetInt32());

        var attempt = await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId }));
        var attemptId = attempt.GetProperty("id").GetInt32();
        Assert.Equal(9, attempt.GetProperty("maxScore").GetInt32());

        // Második indítás: ugyanaz a kitöltés folytatódik
        var resumed = await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId }));
        Assert.Equal(attemptId, resumed.GetProperty("id").GetInt32());
        Assert.True(resumed.GetProperty("resumed").GetBoolean());

        var questions = await ReadJsonAsync(await student.GetAsync($"/api/question/exam/{DemoExamId}"));
        var mc1 = QuestionId(questions, "multiple_choice");
        var shortQ = QuestionId(questions, "short_answer");
        var essay = QuestionId(questions, "essay");

        // Nem létező lehetőség elutasítva
        var bad = await student.PostAsJsonAsync("/api/examattempt/submit-answer",
            new { examAttemptId = attemptId, questionId = mc1, responseText = "42" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit-answer", new { examAttemptId = attemptId, questionId = mc1, responseText = "4" }));
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit-answer", new { examAttemptId = attemptId, questionId = shortQ, responseText = " 5 " }));
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit-answer", new { examAttemptId = attemptId, questionId = essay, responseText = "a² + b² = c²" }));
        // a második feleletválasztós kérdés megválaszolatlan marad

        // Javítani csak beadás után lehet
        var early = await ReadJsonAsync(await teacher.GetAsync($"/api/examattempt/{attemptId}"));
        var earlyAnswerId = early.GetProperty("answers")[0].GetProperty("id").GetInt32();
        var earlyGrade = await teacher.PostAsJsonAsync("/api/examattempt/grade-answer", new { answerId = earlyAnswerId, points = 1 });
        Assert.Equal(HttpStatusCode.Conflict, earlyGrade.StatusCode);

        var submitted = await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/submit", new { examAttemptId = attemptId }));
        Assert.Equal("submitted", submitted.GetProperty("status").GetString());

        // Beadás után nem lehet válaszolni
        var late = await student.PostAsJsonAsync("/api/examattempt/submit-answer", new { examAttemptId = attemptId, questionId = mc1, responseText = "3" });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);

        var details = await ReadJsonAsync(await teacher.GetAsync($"/api/examattempt/{attemptId}"));
        var answers = details.GetProperty("answers").EnumerateArray().ToList();
        Assert.Equal(4, answers.Count); // a hiányzó válasz is bekerült

        int? PointsFor(int questionId) => answers
            .Single(a => a.GetProperty("questionId").GetInt32() == questionId)
            .GetProperty("pointsAwarded") is { ValueKind: JsonValueKind.Number } p ? p.GetInt32() : null;

        Assert.Equal(1, PointsFor(mc1));
        Assert.Equal(2, PointsFor(shortQ));
        Assert.Null(PointsFor(essay));

        // Túl sok pont elutasítva, majd helyes javítás → graded
        var essayAnswerId = answers.Single(a => a.GetProperty("questionId").GetInt32() == essay).GetProperty("id").GetInt32();
        var tooMuch = await teacher.PostAsJsonAsync("/api/examattempt/grade-answer", new { answerId = essayAnswerId, points = 99 });
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);

        var graded = await ReadJsonAsync(await teacher.PostAsJsonAsync("/api/examattempt/grade-answer",
            new { answerId = essayAnswerId, points = 4, notes = "Jó" }));
        Assert.Equal("graded", graded.GetProperty("attemptStatus").GetString());
        Assert.Equal(7, graded.GetProperty("totalScore").GetInt32());

        // Újraindítás nem lehetséges
        var retake = await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId });
        Assert.Equal(HttpStatusCode.Conflict, retake.StatusCode);

        // Elkezdett vizsga kérdései és maga a vizsga nem törölhető
        Assert.Equal(HttpStatusCode.Conflict, (await teacher.DeleteAsync($"/api/question/{essay}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await teacher.DeleteAsync($"/api/exam/{DemoExamId}")).StatusCode);
    }

    [Fact]
    public async Task Started_exam_cannot_be_moved_to_another_class_but_can_be_rescheduled()
    {
        var student = await LoginAsync(StudentEmail);
        await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId }));

        var sa = await LoginAsync(SuperAdminEmail);
        var exam = await ReadJsonAsync(await sa.GetAsync($"/api/exam/{DemoExamId}"));
        var start = exam.GetProperty("startTime").GetDateTime();
        var end = exam.GetProperty("endTime").GetDateTime();

        var move = await sa.PutAsJsonAsync("/api/exam/update", new
        {
            id = DemoExamId, name = "Áthelyezett", subjectId = 1, organizationUnitId = 2,
            startTime = start, endTime = end, isActive = true
        });
        Assert.Equal(HttpStatusCode.Conflict, move.StatusCode);

        var extend = await sa.PutAsJsonAsync("/api/exam/update", new
        {
            id = DemoExamId, name = "Hosszabbított", subjectId = 1, organizationUnitId = 1,
            startTime = start, endTime = end.AddDays(1), isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, extend.StatusCode);
    }

    [Fact]
    public async Task Concurrent_saves_of_the_same_new_answer_do_not_fail()
    {
        var student = await LoginAsync(StudentEmail);
        var attempt = await ReadJsonAsync(await student.PostAsJsonAsync("/api/examattempt/start", new { examId = DemoExamId }));
        var attemptId = attempt.GetProperty("id").GetInt32();
        var questions = await ReadJsonAsync(await student.GetAsync($"/api/question/exam/{DemoExamId}"));
        var essay = QuestionId(questions, "essay");

        // Gépelés utáni automatikus mentés és a mező elhagyása egyszerre
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(i =>
            student.PostAsJsonAsync("/api/examattempt/submit-answer",
                new { examAttemptId = attemptId, questionId = essay, responseText = $"válasz {i}" })));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var details = await ReadJsonAsync(await student.GetAsync($"/api/examattempt/{attemptId}"));
        Assert.Single(details.GetProperty("answers").EnumerateArray(), a => a.GetProperty("questionId").GetInt32() == essay);
    }

    [Fact]
    public async Task Teacher_can_create_exam_only_in_own_class_and_subject()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var start = DateTime.UtcNow.AddHours(1);

        // 10.A (1) + Matematika (1) → saját
        var own = await teacher.PostAsJsonAsync("/api/exam/create", new
        {
            name = "Saját vizsga", subjectId = 1, organizationUnitId = 1,
            startTime = start, endTime = start.AddHours(1), isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);

        // 11.B (2) → nem saját
        var foreign = await teacher.PostAsJsonAsync("/api/exam/create", new
        {
            name = "Idegen vizsga", subjectId = 1, organizationUnitId = 2,
            startTime = start, endTime = start.AddHours(1), isActive = true
        });
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
    }

    [Fact]
    public async Task Exam_times_are_returned_as_utc()
    {
        var teacher = await LoginAsync(TeacherEmail);
        var exam = await ReadJsonAsync(await teacher.GetAsync($"/api/exam/{DemoExamId}"));
        Assert.EndsWith("Z", exam.GetProperty("startTime").GetString());
    }

    [Fact]
    public async Task Same_class_can_have_multiple_teachers()
    {
        // Korábban egy egység csak egy tanárhoz tartozhatott (egy-a-többhöz kapcsolat volt)
        var secondTeacherId = await CreateUserAsync("teacher", "second@system.local",
            new { organizationUnitIds = new[] { 1 }, subjectIds = new[] { 1 } });
        Assert.True(secondTeacherId > 0);

        var first = await LoginAsync(TeacherEmail);
        var second = await LoginAsync("second@system.local");

        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync($"/api/exam/{DemoExamId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync($"/api/exam/{DemoExamId}")).StatusCode);
    }

    [Fact]
    public async Task User_list_without_role_filter_returns_everyone()
    {
        var sa = await LoginAsync(SuperAdminEmail);
        var list = await ReadJsonAsync(await sa.GetAsync("/api/user/list"));
        Assert.Equal(3, list.GetProperty("totalCount").GetInt32());
    }
}
