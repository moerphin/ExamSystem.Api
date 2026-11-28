using System.ComponentModel.DataAnnotations;

namespace ExamSystem.Api.Dtos;

public class LoginDto
{
    [Required(ErrorMessage = "Az email cím kötelező.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "A jelszó kötelező.")]
    public string Password { get; set; } = "";
}

public class StudentRegisterDto
{
    [Required(ErrorMessage = "A név kötelező.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "A név 2–100 karakter lehet.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Az email cím kötelező.")]
    [EmailAddress(ErrorMessage = "Érvénytelen email cím.")]
    [StringLength(200)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "A jelszó kötelező.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "A jelszónak legalább 8 karakteresnek kell lennie.")]
    public string Password { get; set; } = "";
}
