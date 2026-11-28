namespace ExamSystem.Api.Utils;

public static class EmailHelper
{
    /// <summary>Az e-mail címeket mindig vágott, kisbetűs formában tároljuk és keressük.</summary>
    public static string Normalize(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();
}
