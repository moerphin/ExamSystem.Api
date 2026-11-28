using System.ComponentModel.DataAnnotations;
using ExamSystem.Api.Models;

namespace ExamSystem.Api.Dtos;

public class QuestionDataDto
{
    [Required(ErrorMessage = "A kérdés szövege kötelező.")]
    [StringLength(4000, MinimumLength = 1)]
    public string Text { get; set; } = "";

    /// <summary>multiple_choice, short_answer vagy essay</summary>
    public string QuestionType { get; set; } = QuestionTypes.MultipleChoice;

    /// <summary>Feleletválasztósnál vesszővel elválasztott lehetőségek.</summary>
    [StringLength(4000)]
    public string? Options { get; set; }

    [StringLength(1000)]
    public string? CorrectAnswer { get; set; }

    [Range(0, 1000, ErrorMessage = "A pontszám 0 és 1000 között lehet.")]
    public int MaxPoints { get; set; } = 1;

    public int Order { get; set; }
}

public class CreateQuestionDto : QuestionDataDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Érvénytelen vizsga azonosító.")]
    public int ExamId { get; set; }
}

public class UpdateQuestionDto : QuestionDataDto
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
}
