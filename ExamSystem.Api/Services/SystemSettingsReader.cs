using ExamSystem.Api.Data;
using ExamSystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Services;

public static class SystemSettingsReader
{
    /// <summary>Engedélyezett-e a diákok önregisztrációja (alapértelmezés: igen).</summary>
    public static async Task<bool> SelfRegistrationEnabledAsync(AppDbContext db)
    {
        var value = await db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == TerminologyKeys.SelfRegistrationSettingKey)
            .Select(s => s.Value)
            .FirstOrDefaultAsync();
        return value == null || !value.Equals("false", StringComparison.OrdinalIgnoreCase);
    }
}
