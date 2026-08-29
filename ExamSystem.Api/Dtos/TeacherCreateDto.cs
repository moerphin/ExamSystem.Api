namespace ExamSystem.Api.Dtos;

public class TeacherCreateDto
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public int? OrganizationUnitId { get; set; }
    public List<int>? SubjectIds { get; set; }
}
