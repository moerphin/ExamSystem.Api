using System.ComponentModel.DataAnnotations;

namespace ExamSystem.Api.Dtos;

public class CreateExamAttemptDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Érvénytelen vizsga azonosító.")]
    public int ExamId { get; set; }
}

public class SubmitAnswerDto
{
    [Range(1, int.MaxValue)] public int ExamAttemptId { get; set; }
    [Range(1, int.MaxValue)] public int QuestionId { get; set; }

    [StringLength(10000, ErrorMessage = "A válasz legfeljebb 10 000 karakter lehet.")]
    public string? ResponseText { get; set; }
}

public class SubmitExamAttemptDto
{
    [Range(1, int.MaxValue)] public int ExamAttemptId { get; set; }
}

public class GradeAnswerDto
{
    [Range(1, int.MaxValue)] public int AnswerId { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "A pontszám nem lehet negatív.")]
    public int Points { get; set; }

    [StringLength(2000)]
    public string? Notes { get; set; }
}
