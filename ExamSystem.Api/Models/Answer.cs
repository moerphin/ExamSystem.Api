namespace ExamSystem.Api.Models;

public class Answer
{
    public int Id { get; set; }

    // Which exam attempt this answer belongs to
    public int ExamAttemptId { get; set; }
    public ExamAttempt? ExamAttempt { get; set; }

    // Which question is being answered
    public int QuestionId { get; set; }
    public Question? Question { get; set; }

    // Student's response
    public string ResponseText { get; set; } = "";

    // Points awarded (null if not yet graded)
    public int? PointsAwarded { get; set; }

    // Grader notes
    public string? GraderNotes { get; set; }

    // When submitted
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
}
