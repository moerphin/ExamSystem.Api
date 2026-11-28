namespace ExamSystem.Api.Models;

public class Terminology
{
    public int Id { get; set; }
    public int EnvId { get; set; }          // 1 = iskolai, 2 = vállalati
    public string Key { get; set; } = "";   // pl. "Subject"
    public string Value { get; set; } = ""; // pl. "Tantárgy" vagy "Témakör"
}
