namespace ExamSystem.Api.Dtos;

public class UserCreateDto
{
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string Role { get; set; } // "Student", "Teacher", "Admin"
    public required string Password { get; set; }

    // Student esetén kötelező
    public int? PrimaryOrganizationUnitId { get; set; }

    // Teacher esetén opcionális (több OU is lehet)
    public List<int>? OrganizationUnitIds { get; set; }
}
