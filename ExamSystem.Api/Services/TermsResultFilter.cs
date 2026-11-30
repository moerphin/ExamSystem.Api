using System.Text.RegularExpressions;
using ExamSystem.Api.Data;
using ExamSystem.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Services;

/// <summary>
/// A szöveges válaszüzenetekben lévő megnevezés-helyőrzőket (pl. „{OrganizationUnit} nem található.”)
/// az aktuális környezet megnevezésére cseréli (Osztály / Részleg …).
/// Nagy kezdőbetűs helyőrző → nagy kezdőbetű, kis kezdőbetűs → kisbetűs alak (mondat közepére).
/// Használható kulcsok: Subject, SubjectPlural, OrganizationUnit, OrganizationUnitPlural, Teacher, TeacherPlural, Student, StudentPlural.
/// </summary>
public partial class TermsResultFilter : IAsyncResultFilter
{
    [GeneratedRegex(@"\{([A-Za-z]+)\}")]
    private static partial Regex Placeholder();

    private readonly AppDbContext _db;

    public TermsResultFilter(AppDbContext db)
    {
        _db = db;
    }

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { Value: string message } result && message.Contains('{'))
        {
            var terms = await LoadTermsAsync();
            result.Value = Placeholder().Replace(message, m =>
            {
                var token = m.Groups[1].Value;
                var key = char.ToUpperInvariant(token[0]) + token[1..];
                if (!terms.TryGetValue(key, out var value))
                    return m.Value;
                return char.IsLower(token[0])
                    ? char.ToLower(value[0], new System.Globalization.CultureInfo("hu-HU")) + value[1..]
                    : value;
            });
        }

        await next();
    }

    private async Task<Dictionary<string, string>> LoadTermsAsync()
    {
        var envValue = await _db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == TerminologyKeys.EnvironmentSettingKey).Select(s => s.Value).FirstOrDefaultAsync();
        var env = int.TryParse(envValue, out var e) && TerminologyKeys.Environments.ContainsKey(e) ? e : 1;

        var terms = await _db.Terminologies.AsNoTracking()
            .Where(t => t.EnvId == env)
            .ToDictionaryAsync(t => t.Key, t => t.Value);
        foreach (var (key, value) in TerminologyKeys.Defaults[env])
            terms.TryAdd(key, value);
        return terms;
    }
}
