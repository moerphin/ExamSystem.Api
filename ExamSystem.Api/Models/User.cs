namespace ExamSystem.Api.Models;

public class User
{
    public int Id { get; set; }          
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "Student"; 
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;

    // STUDENT: 1 OU
    public int? PrimaryOrganizationUnitId { get; set; }
    public OrganizationUnit? PrimaryOrganizationUnit { get; set; }

    // TEACHER: több OU
    public List<OrganizationUnit> OrganizationUnits { get; set; } = new();

    // SUBJECTS: több tantárgy
    public List<Subject> Subjects { get; set; } = new();
}
