namespace ExamSystem.Api.Models;

/// <summary>
/// Pótlási lehetőség: a diák a vizsga ablakán kívül is elkezdheti a vizsgát a megadott időpontig.
/// </summary>
public class ExamMakeup
{
    public int Id { get; set; }

    public int ExamId { get; set; }
    public Exam? Exam { get; set; }

    public int StudentId { get; set; }
    public User? Student { get; set; }

    /// <summary>Eddig kezdhető el (UTC).</summary>
    public DateTime AvailableUntil { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
