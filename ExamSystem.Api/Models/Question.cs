namespace ExamSystem.Api.Models;

public class Question
{
    public int Id { get; set; }

    // Which exam this question belongs to
    public int ExamId { get; set; }
    public Exam? Exam { get; set; }

    // Question text
    public string Text { get; set; } = "";

    // Question type: "multiple_choice", "short_answer", "essay"
    public string QuestionType { get; set; } = QuestionTypes.MultipleChoice;

    // Feleletválasztósnál: vesszővel elválasztott lehetőségek
    public string? Options { get; set; }

    // Correct answer (for auto-grading)
    public string? CorrectAnswer { get; set; }

    // Points for this question
    public int MaxPoints { get; set; } = 1;

    // Order in the exam
    public int Order { get; set; } = 0;

    // Created at
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
