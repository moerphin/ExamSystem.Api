using System.ComponentModel.DataAnnotations;

namespace ExamSystem.Api.Dtos;

// Szervezeti egységek és tantárgyak: azonos szerkezetű DTO-k

public class NamedItemCreateDto
{
    [Required(ErrorMessage = "A név kötelező.")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "A név legfeljebb 100 karakter lehet.")]
    public string Name { get; set; } = "";
}

public class NamedItemUpdateDto
{
    [Range(1, int.MaxValue)] public int Id { get; set; }

    [Required(ErrorMessage = "A név kötelező.")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "A név legfeljebb 100 karakter lehet.")]
    public string Name { get; set; } = "";
}

public class ChangeActiveDto
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    public bool IsActive { get; set; }
}
