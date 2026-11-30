using System.ComponentModel.DataAnnotations;
using ExamSystem.Api.Data;
using ExamSystem.Api.Models;
using ExamSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

public class SetEnvironmentDto
{
    [Range(1, 2, ErrorMessage = "Ismeretlen környezet (1 = iskolai, 2 = vállalati).")]
    public int Environment { get; set; }
}

public class SetSelfRegistrationDto
{
    public bool Enabled { get; set; }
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

    /// <summary>
    /// A belépő oldal tájékoztatója: demo módban a demo fiókok, első indításkor (csak a superadmin létezik)
    /// útmutatás a superadmin belépéshez. Más esetben semmi.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("login-info")]
    public async Task<IActionResult> GetLoginInfo([FromServices] IConfiguration config)
    {
        var demoPassword = config["Seed:DemoPassword"] ?? "passw0rd";
        var demo = config.GetValue<bool>("Seed:DemoData") &&
                   await _db.Users.AnyAsync(u => u.Email == "teacher@system.local" || u.Email == "student@system.local");

        var onlySuperAdmin = !demo && await _db.Users.CountAsync() == 1 &&
                             await _db.Users.AnyAsync(u => u.Role == Roles.SuperAdmin);
        var superAdminEmail = onlySuperAdmin
            ? await _db.Users.Where(u => u.Role == Roles.SuperAdmin).Select(u => u.Email).FirstAsync()
            : null;

        return Ok(new
        {
            DemoData = demo,
            DemoAccounts = demo
                ? new[]
                {
                    new { Role = Roles.SuperAdmin, Email = "superadmin@system.local", Password = demoPassword },
                    new { Role = Roles.Teacher, Email = "teacher@system.local", Password = demoPassword },
                    new { Role = Roles.Student, Email = "student@system.local", Password = demoPassword }
                }
                : null,
            FirstRun = onlySuperAdmin,
            SelfRegistration = await SystemSettingsReader.SelfRegistrationEnabledAsync(_db),
            SuperAdminEmail = superAdminEmail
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
            SelfRegistration = await SystemSettingsReader.SelfRegistrationEnabledAsync(_db),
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

    /// <summary>Diákok önregisztrációjának be- és kikapcsolása.</summary>
    [Authorize(Roles = Roles.SuperAdmin)]
    [HttpPut("self-registration")]
    public async Task<IActionResult> SetSelfRegistration(SetSelfRegistrationDto dto)
    {
        var setting = await _db.SystemSettings.FirstOrDefaultAsync(s => s.Key == TerminologyKeys.SelfRegistrationSettingKey);
        if (setting == null)
        {
            setting = new SystemSettings { Key = TerminologyKeys.SelfRegistrationSettingKey };
            _db.SystemSettings.Add(setting);
        }

        setting.Value = dto.Enabled ? "true" : "false";
        await _db.SaveChangesAsync();
        return Ok(new { SelfRegistration = dto.Enabled });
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
