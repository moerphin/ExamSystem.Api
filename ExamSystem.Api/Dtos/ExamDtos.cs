using System.ComponentModel.DataAnnotations;

namespace ExamSystem.Api.Dtos;

public class CreateExamDto
{
    [Required(ErrorMessage = "A vizsga neve kötelező.")]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Érvénytelen tantárgy azonosító.")]
    public int SubjectId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Érvénytelen szervezeti egység azonosító.")]
    public int OrganizationUnitId { get; set; }

    /// <summary>UTC időpont (ISO 8601, pl. "2026-11-28T10:00:00Z").</summary>
    public DateTime StartTime { get; set; }

    /// <summary>UTC időpont.</summary>
    public DateTime EndTime { get; set; }

    public bool IsActive { get; set; } = true;
}

public class UpdateExamDto : CreateExamDto
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
}
