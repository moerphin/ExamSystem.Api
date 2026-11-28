using System.ComponentModel.DataAnnotations;
using ExamSystem.Api.Data;
using ExamSystem.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

public class SetEnvironmentDto
{
    [Range(1, 2, ErrorMessage = "Ismeretlen környezet (1 = iskolai, 2 = vállalati).")]
    public int Environment { get; set; }
}

public class SetTermDto
{
    [Range(1, 2)] public int EnvId { get; set; }

    [Required] public string Key { get; set; } = "";

    [Required(ErrorMessage = "A megnevezés nem lehet üres.")]
    [StringLength(50, MinimumLength = 1, ErrorMessage = "A megnevezés legfeljebb 50 karakter lehet.")]
    public string Value { get; set; } = "";
}

/// <summary>
/// Rendszerbeállítások: iskolai / vállalati környezet és a felületen megjelenő megnevezések
/// (pl. „Osztály” ↔ „Részleg”). Olvasni bárki tudja (a belépő oldal is), módosítani csak a superadmin.
/// </summary>
public class SettingsController : ApiControllerBase
{
    private readonly AppDbContext _db;

    public SettingsController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Az aktuális környezet és annak megnevezései.</summary>
    [AllowAnonymous]
    [HttpGet("terminology")]
    public async Task<IActionResult> GetTerminology()
    {
        var environment = await GetEnvironmentAsync();
        var terms = await _db.Terminologies.AsNoTracking()
            .Where(t => t.EnvId == environment)
            .ToDictionaryAsync(t => t.Key, t => t.Value);

        // hiányzó kulcs esetén az alapérték
        foreach (var (key, value) in TerminologyKeys.Defaults[environment])
            terms.TryAdd(key, value);

        return Ok(new
        {
            Environment = environment,
            EnvironmentName = TerminologyKeys.Environments[environment],
            Terms = terms
        });
    }

    /// <summary>Minden környezet összes megnevezése (szerkesztéshez).</summary>
    [Authorize(Roles = Roles.SuperAdmin)]
    [HttpGet("terminology/all")]
    public async Task<IActionResult> GetAllTerminology()
    {
        var rows = await _db.Terminologies.AsNoTracking().ToListAsync();
        return Ok(new
        {
            Environment = await GetEnvironmentAsync(),
            Environments = TerminologyKeys.Environments.Select(e => new { Id = e.Key, Name = e.Value }),
            Keys = TerminologyKeys.Defaults[1].Keys,
            Terms = rows.Select(t => new { t.EnvId, t.Key, t.Value })
        });
    }

    [Authorize(Roles = Roles.SuperAdmin)]
    [HttpPut("environment")]
    public async Task<IActionResult> SetEnvironment(SetEnvironmentDto dto)
    {
        var setting = await _db.SystemSettings.FirstOrDefaultAsync(s => s.Key == TerminologyKeys.EnvironmentSettingKey);
        if (setting == null)
        {
            setting = new SystemSettings { Key = TerminologyKeys.EnvironmentSettingKey };
            _db.SystemSettings.Add(setting);
        }

        setting.Value = dto.Environment.ToString();
        await _db.SaveChangesAsync();
        return Ok(new { dto.Environment, EnvironmentName = TerminologyKeys.Environments[dto.Environment] });
    }

    [Authorize(Roles = Roles.SuperAdmin)]
    [HttpPut("terminology")]
    public async Task<IActionResult> SetTerm(SetTermDto dto)
    {
        if (!TerminologyKeys.IsValidKey(dto.Key))
            return BadRequest("Ismeretlen megnevezés-kulcs.");

        var term = await _db.Terminologies.FirstOrDefaultAsync(t => t.EnvId == dto.EnvId && t.Key == dto.Key);
        if (term == null)
        {
            term = new Terminology { EnvId = dto.EnvId, Key = dto.Key };
            _db.Terminologies.Add(term);
        }

        term.Value = dto.Value.Trim();
        await _db.SaveChangesAsync();
        return Ok(new { term.EnvId, term.Key, term.Value });
    }

    private async Task<int> GetEnvironmentAsync()
    {
        var value = await _db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == TerminologyKeys.EnvironmentSettingKey)
            .Select(s => s.Value)
            .FirstOrDefaultAsync();

        return int.TryParse(value, out var env) && TerminologyKeys.Environments.ContainsKey(env) ? env : 1;
    }
}
