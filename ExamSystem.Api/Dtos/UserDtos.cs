using System.ComponentModel.DataAnnotations;

namespace ExamSystem.Api.Dtos;

public abstract class UserCreateBaseDto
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

public class StudentCreateDto : UserCreateBaseDto
{
    /// <summary>Elsődleges szervezeti egység. Tanár által létrehozott diáknál kötelező.</summary>
    public int? OrganizationUnitId { get; set; }

    public List<int>? SubjectIds { get; set; }
}

public class TeacherCreateDto : UserCreateBaseDto
{
    public List<int>? OrganizationUnitIds { get; set; }
    public List<int>? SubjectIds { get; set; }
}

public class AdminCreateDto : UserCreateBaseDto
{
}

public class AssignOrganizationDto
{
    [Range(1, int.MaxValue)] public int UserId { get; set; }
    [Range(1, int.MaxValue)] public int OrganizationUnitId { get; set; }
}

public class AssignSubjectDto
{
    [Range(1, int.MaxValue)] public int UserId { get; set; }
    [Range(1, int.MaxValue)] public int SubjectId { get; set; }
}

public class ChangeNameDto
{
    [Range(1, int.MaxValue)] public int UserId { get; set; }

    [Required(ErrorMessage = "A név kötelező.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "A név 2–100 karakter lehet.")]
    public string NewName { get; set; } = "";
}

public class ChangeEmailDto
{
    [Range(1, int.MaxValue)] public int UserId { get; set; }

    [Required(ErrorMessage = "Az email cím kötelező.")]
    [EmailAddress(ErrorMessage = "Érvénytelen email cím.")]
    [StringLength(200)]
    public string NewEmail { get; set; } = "";
}

public class ChangePasswordDto
{
    [Range(1, int.MaxValue)] public int UserId { get; set; }

    [Required(ErrorMessage = "Az új jelszó kötelező.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "A jelszónak legalább 8 karakteresnek kell lennie.")]
    public string NewPassword { get; set; } = "";

    /// <summary>Saját jelszó módosításánál kötelező.</summary>
    public string? CurrentPassword { get; set; }
}

public class ChangeRoleDto
{
    [Range(1, int.MaxValue)] public int UserId { get; set; }

    [Required(ErrorMessage = "Az új szerepkör kötelező.")]
    public string NewRole { get; set; } = "";
}

public class ChangeUserActiveDto
{
    [Range(1, int.MaxValue)] public int UserId { get; set; }
    public bool IsActive { get; set; }
}
