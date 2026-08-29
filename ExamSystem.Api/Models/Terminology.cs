public class Terminology
{
    public int Id { get; set; }
    public int EnvId { get; set; }        // 1 vagy 2
    public string Key { get; set; } = ""; // pl. "Subject"
    public string Value { get; set; } = ""; // pl. "Tantárgy" vagy "Témakör"
}
