namespace ExamSystem.Api.Models;
public class Subject
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<User> Users { get; set; } = new();
}
