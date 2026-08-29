namespace ExamSystem.Api.Dtos;

public class StudentCreateDto
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public int? OrganizationUnitId { get; set; }
}
