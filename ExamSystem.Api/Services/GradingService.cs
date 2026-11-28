using ExamSystem.Api.Models;

namespace ExamSystem.Api.Services;

/// <summary>Automatikus pontozás és összpontszám-számítás.</summary>
public static class GradingService
{
    public static IReadOnlyList<string> ParseOptions(string? options) =>
        (options ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

    /// <summary>
    /// Automatikusan pontozható-e a kérdés: feleletválasztós vagy rövid válaszos, megadott helyes válasszal.
    /// Az esszét mindig tanár pontozza.
    /// </summary>
    public static bool IsAutoGradable(Question question) =>
        question.QuestionType is QuestionTypes.MultipleChoice or QuestionTypes.ShortAnswer &&
        !string.IsNullOrWhiteSpace(question.CorrectAnswer);

    /// <summary>A válasz pontja, ha automatikusan pontozható; különben null (kézi javításra vár).</summary>
    public static int? AutoGrade(Question question, string? response)
    {
        if (string.IsNullOrWhiteSpace(response))
            return 0; // üres / hiányzó válasz minden típusnál 0 pont

        if (!IsAutoGradable(question))
            return null;

        return NormalizeAnswer(response) == NormalizeAnswer(question.CorrectAnswer) ? question.MaxPoints : 0;
    }

    /// <summary>
    /// Beadáskor: minden kérdéshez legyen válasz (a hiányzók üresen, 0 ponttal),
    /// az automatikusan pontozhatók megkapják a pontjukat, majd frissül az állapot.
    /// </summary>
    public static void FinalizeAttempt(ExamAttempt attempt, IEnumerable<Question> questions, DateTime now)
    {
        var questionList = questions.ToList();
        var answersByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId);

        foreach (var question in questionList)
        {
            if (!answersByQuestion.TryGetValue(question.Id, out var answer))
            {
                answer = new Answer { QuestionId = question.Id, ResponseText = "", SubmittedAt = now };
                attempt.Answers.Add(answer);
            }

            // A tanár által már adott pontot nem írjuk felül
            answer.PointsAwarded ??= AutoGrade(question, answer.ResponseText);
        }

        attempt.FinishedAt ??= now;
        attempt.MaxScore = questionList.Sum(q => q.MaxPoints);
        RecalculateStatus(attempt);
    }

    /// <summary>Ha minden válasz pontozva van: "graded" és összpontszám; különben "submitted".</summary>
    public static void RecalculateStatus(ExamAttempt attempt)
    {
        if (attempt.Answers.All(a => a.PointsAwarded.HasValue))
        {
            attempt.TotalScore = attempt.Answers.Sum(a => a.PointsAwarded ?? 0);
            attempt.Status = AttemptStatus.Graded;
        }
        else
        {
            attempt.TotalScore = null;
            attempt.Status = AttemptStatus.Submitted;
        }
    }

    public static string NormalizeAnswer(string? s) =>
        string.Join(' ', (s ?? string.Empty).Trim().ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
