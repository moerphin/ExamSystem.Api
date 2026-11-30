namespace ExamSystem.Api.Models;

public class ExamAttempt
{
    public int Id { get; set; }

    // Which exam is being taken
    public int ExamId { get; set; }
    public Exam? Exam { get; set; }

    // Which student is taking it
    public int StudentId { get; set; }
    public User? Student { get; set; }

    // When did they start
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    // When did they finish (null if still in progress)
    public DateTime? FinishedAt { get; set; }

    // Egyéni határidő (pótidő / újranyitás). Ha meg van adva, ez az érvényes határidő.
    public DateTime? DeadlineOverride { get; set; }

    // Total score
    public int? TotalScore { get; set; }

    // Maximum possible score
    public int MaxScore { get; set; } = 0;

    // Status: "in_progress", "submitted", "graded"
    public string Status { get; set; } = AttemptStatus.InProgress;

    // Answers submitted by the student
    public List<Answer> Answers { get; set; } = new();
}
