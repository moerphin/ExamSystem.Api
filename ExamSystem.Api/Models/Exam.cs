namespace ExamSystem.Api.Models;

public class Exam
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    // Tantárgy
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }

    // OU (ahol a vizsga történik)
    public int OrganizationUnitId { get; set; }
    public OrganizationUnit? OrganizationUnit { get; set; }

    // Ki hozta létre (teacher vagy admin)
    public int CreatorId { get; set; }
    public User? Creator { get; set; }

    // Mikor van
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }

    // Kitöltési időkorlát percben (a kezdéstől számítva, de legkésőbb EndTime). Null = nincs külön korlát.
    public int? DurationMinutes { get; set; }

    // Aktív / inaktív
    public bool IsActive { get; set; } = true;

    // Questions for this exam
    public List<Question> Questions { get; set; } = new();

    // Exam attempts (students taking the exam)
    public List<ExamAttempt> Attempts { get; set; } = new();
}
