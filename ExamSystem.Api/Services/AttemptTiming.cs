using ExamSystem.Api.Models;

namespace ExamSystem.Api.Services;

/// <summary>Egy kitöltés érvényes határideje.</summary>
public static class AttemptTiming
{
    /// <summary>
    /// Egyéni határidő (pótidő, újranyitás, pótlás), ha van; különben a kezdés + időkorlát,
    /// de legkésőbb a vizsga vége. Időkorlát nélkül a vizsga vége.
    /// </summary>
    public static DateTime Deadline(ExamAttempt attempt, Exam exam)
    {
        if (attempt.DeadlineOverride is DateTime custom)
            return custom;

        if (exam.DurationMinutes is int minutes)
        {
            var byDuration = attempt.StartedAt.AddMinutes(minutes);
            return byDuration < exam.EndTime ? byDuration : exam.EndTime;
        }

        return exam.EndTime;
    }

    /// <summary>Pótlással indított kitöltés határideje: a pótlás vége, időkorláttal legfeljebb kezdés + X perc.</summary>
    public static DateTime MakeupDeadline(Exam exam, ExamMakeup makeup, DateTime startedAt)
    {
        if (exam.DurationMinutes is int minutes)
        {
            var byDuration = startedAt.AddMinutes(minutes);
            return byDuration < makeup.AvailableUntil ? byDuration : makeup.AvailableUntil;
        }

        return makeup.AvailableUntil;
    }

    public static bool IsExpired(ExamAttempt attempt, Exam exam, DateTime now) => now > Deadline(attempt, exam);
}
