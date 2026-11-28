using ExamSystem.Api.Models;
using ExamSystem.Api.Services;

namespace ExamSystem.Tests;

public class GradingServiceTests
{
    private static Question Mc(int id, string correct, int points = 1) => new()
    {
        Id = id, QuestionType = QuestionTypes.MultipleChoice, Options = "3,4,5", CorrectAnswer = correct, MaxPoints = points
    };

    private static Question Short(int id, string? correct, int points = 2) => new()
    {
        Id = id, QuestionType = QuestionTypes.ShortAnswer, CorrectAnswer = correct, MaxPoints = points
    };

    private static Question Essay(int id, int points = 5) => new()
    {
        Id = id, QuestionType = QuestionTypes.Essay, MaxPoints = points
    };

    [Theory]
    [InlineData("4", 1)]
    [InlineData(" 4 ", 1)]
    [InlineData("5", 0)]
    public void Multiple_choice_is_auto_graded(string response, int expected)
    {
        Assert.Equal(expected, GradingService.AutoGrade(Mc(1, "4"), response));
    }

    [Fact]
    public void Short_answer_comparison_ignores_case_and_extra_spaces()
    {
        Assert.Equal(2, GradingService.AutoGrade(Short(1, "Budapest  Főváros"), "  budapest főváros "));
    }

    [Fact]
    public void Essay_and_short_answer_without_key_need_manual_grading()
    {
        Assert.Null(GradingService.AutoGrade(Essay(1), "hosszú válasz"));
        Assert.Null(GradingService.AutoGrade(Short(2, null), "valami"));
    }

    [Fact]
    public void Empty_answer_is_zero_points_even_for_essay()
    {
        Assert.Equal(0, GradingService.AutoGrade(Essay(1), "   "));
    }

    [Fact]
    public void Finalize_adds_missing_answers_and_waits_for_manual_grading()
    {
        var questions = new[] { Mc(1, "4"), Short(2, "5"), Essay(3) };
        var attempt = new ExamAttempt
        {
            Answers =
            {
                new Answer { QuestionId = 1, ResponseText = "4" },
                new Answer { QuestionId = 3, ResponseText = "Pitagorasz..." }
            }
        };

        var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        GradingService.FinalizeAttempt(attempt, questions, now);

        Assert.Equal(3, attempt.Answers.Count);
        Assert.Equal(1, attempt.Answers.Single(a => a.QuestionId == 1).PointsAwarded);
        Assert.Equal(0, attempt.Answers.Single(a => a.QuestionId == 2).PointsAwarded); // hiányzó válasz
        Assert.Null(attempt.Answers.Single(a => a.QuestionId == 3).PointsAwarded);    // esszé
        Assert.Equal(AttemptStatus.Submitted, attempt.Status);
        Assert.Null(attempt.TotalScore);
        Assert.Equal(8, attempt.MaxScore);
        Assert.Equal(now, attempt.FinishedAt);
    }

    [Fact]
    public void Attempt_becomes_graded_when_every_answer_has_points()
    {
        var attempt = new ExamAttempt
        {
            Answers =
            {
                new Answer { QuestionId = 1, PointsAwarded = 1 },
                new Answer { QuestionId = 2, PointsAwarded = 3 }
            }
        };

        GradingService.RecalculateStatus(attempt);

        Assert.Equal(AttemptStatus.Graded, attempt.Status);
        Assert.Equal(4, attempt.TotalScore);
    }

    [Fact]
    public void Finalize_keeps_points_already_given_by_teacher()
    {
        var attempt = new ExamAttempt { Answers = { new Answer { QuestionId = 1, ResponseText = "5", PointsAwarded = 1 } } };

        GradingService.FinalizeAttempt(attempt, new[] { Mc(1, "4") }, DateTime.UtcNow);

        Assert.Equal(1, attempt.Answers.Single().PointsAwarded);
    }
}
