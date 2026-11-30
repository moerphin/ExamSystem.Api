using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using ExamSystem.Api.Services;
using ExamSystem.Api.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

public class UserController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly AccessService _access;

    public UserController(AppDbContext db, AccessService access)
    {
        _db = db;
        _access = access;
    }

    // ---------------------------------------------------------
    // SAJÁT ADATOK
    // ---------------------------------------------------------
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var me = await _db.Users
            .Where(u => u.Id == ActorId)
            .Select(u => new
            {
                u.Id,
                u.Name,
                u.Email,
                u.Role,
                u.IsActive,
                PrimaryOrganizationUnit = u.PrimaryOrganizationUnit == null ? null : new { u.PrimaryOrganizationUnit.Id, u.PrimaryOrganizationUnit.Name },
                OrganizationUnits = u.OrganizationUnits.Select(o => new { o.Id, o.Name }).ToList(),
                Subjects = u.Subjects.Select(s => new { s.Id, s.Name }).ToList()
            })
            .FirstOrDefaultAsync();

        return me == null ? NotFound("Felhasználó nem található.") : Ok(me);
    }

    // ---------------------------------------------------------
    // HOZZÁRENDELÉSEK
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpPost("assign-organization")]
    public async Task<IActionResult> AssignOrganization(AssignOrganizationDto dto)
    {
        var user = await _db.Users
            .Include(u => u.OrganizationUnits)
            .FirstOrDefaultAsync(u => u.Id == dto.UserId);
        if (user == null)
            return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanAssign(ActorRole, user.Role))
            return Forbidden("Nincs jogosultság ennek a felhasználónak a besorolását módosítani.");

        var ou = await _db.OrganizationUnits.FindAsync(dto.OrganizationUnitId);
        if (ou == null)
            return NotFound("{OrganizationUnit} nem található.");
        if (!ou.IsActive)
            return BadRequest("A kiválasztott {organizationUnit} inaktív.");

        if (ActorRole == Roles.Teacher)
        {
            var scope = await _access.GetTeacherScopeAsync(ActorId);
            // Tanár: saját egységébe sorolhat, és csak még be nem sorolt vagy a saját egységében lévő diákot
            if (!scope.OrganizationUnitIds.Contains(ou.Id))
                return Forbidden("Csak a hozzád rendelt {organizationUnitPlural} közül választhatsz.");
            if (user.PrimaryOrganizationUnitId != null && !scope.CoversStudent(user))
                return Forbidden("A felhasználó már egy másik {organizationUnit} tagja.");
        }

        if (user.Role == Roles.Student)
        {
            // Diák: pontosan egy elsődleges egység
            user.PrimaryOrganizationUnitId = ou.Id;
            await _db.SaveChangesAsync();
            return Ok("{OrganizationUnit} hozzárendelve.");
        }

        // Tanár / admin: több egység is lehet
        if (!user.OrganizationUnits.Any(o => o.Id == ou.Id))
            user.OrganizationUnits.Add(ou);

        await _db.SaveChangesAsync();
        return Ok("{OrganizationUnit} hozzárendelve.");
    }

    [Authorize(Roles = Roles.Staff)]
    [HttpPost("assign-subject")]
    public async Task<IActionResult> AssignSubject(AssignSubjectDto dto)
    {
        var user = await _db.Users
            .Include(u => u.Subjects)
            .FirstOrDefaultAsync(u => u.Id == dto.UserId);
        if (user == null)
            return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanAssign(ActorRole, user.Role) || !await _access.IsInActorScopeAsync(ActorRole, ActorId, user))
            return Forbidden("Nincs jogosultság ennek a felhasználónak a hozzárendeléseit módosítani.");

        var subject = await _db.Subjects.FindAsync(dto.SubjectId);
        if (subject == null)
            return NotFound("{Subject} nem található.");
        if (!subject.IsActive)
            return BadRequest("A kiválasztott {subject} inaktív.");

        if (ActorRole == Roles.Teacher)
        {
            var scope = await _access.GetTeacherScopeAsync(ActorId);
            if (!scope.SubjectIds.Contains(subject.Id))
                return Forbidden("Csak a hozzád rendelt {subjectPlural} közül választhatsz.");
        }

        if (!user.Subjects.Any(s => s.Id == subject.Id))
            user.Subjects.Add(subject);

        await _db.SaveChangesAsync();
        return Ok("{Subject} hozzárendelve.");
    }

    // ---------------------------------------------------------
    // HOZZÁRENDELÉS VISSZAVONÁSA
    // Ugyanazok a jogosultságok, mint a hozzárendelésnél; inaktív egység / tantárgy is levehető.
    // A meglévő vizsgák és eredmények megmaradnak (a vizsgát admin továbbra is kezeli).
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpPost("unassign-organization")]
    public async Task<IActionResult> UnassignOrganization(AssignOrganizationDto dto)
    {
        var user = await _db.Users
            .Include(u => u.OrganizationUnits)
            .FirstOrDefaultAsync(u => u.Id == dto.UserId);
        if (user == null)
            return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanAssign(ActorRole, user.Role) || !await _access.IsInActorScopeAsync(ActorRole, ActorId, user))
            return Forbidden("Nincs jogosultság ennek a felhasználónak a besorolását módosítani.");

        if (ActorRole == Roles.Teacher)
        {
            var scope = await _access.GetTeacherScopeAsync(ActorId);
            if (!scope.OrganizationUnitIds.Contains(dto.OrganizationUnitId))
                return Forbidden("Csak a hozzád rendelt {organizationUnitPlural} közül választhatsz.");
        }

        if (user.Role == Roles.Student)
        {
            if (user.PrimaryOrganizationUnitId != dto.OrganizationUnitId)
                return NotFound("A felhasználó nem tagja ennek: {organizationUnit}.");
            user.PrimaryOrganizationUnitId = null;
        }
        else
        {
            var ou = user.OrganizationUnits.FirstOrDefault(o => o.Id == dto.OrganizationUnitId);
            if (ou == null)
                return NotFound("A felhasználó nem tagja ennek: {organizationUnit}.");
            user.OrganizationUnits.Remove(ou);
        }

        await _db.SaveChangesAsync();
        return Ok("{OrganizationUnit} eltávolítva.");
    }

    [Authorize(Roles = Roles.Staff)]
    [HttpPost("unassign-subject")]
    public async Task<IActionResult> UnassignSubject(AssignSubjectDto dto)
    {
        var user = await _db.Users
            .Include(u => u.Subjects)
            .FirstOrDefaultAsync(u => u.Id == dto.UserId);
        if (user == null)
            return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanAssign(ActorRole, user.Role) || !await _access.IsInActorScopeAsync(ActorRole, ActorId, user))
            return Forbidden("Nincs jogosultság ennek a felhasználónak a hozzárendeléseit módosítani.");

        if (ActorRole == Roles.Teacher)
        {
            var scope = await _access.GetTeacherScopeAsync(ActorId);
            if (!scope.SubjectIds.Contains(dto.SubjectId))
                return Forbidden("Csak a hozzád rendelt {subjectPlural} közül választhatsz.");
        }

        var subject = user.Subjects.FirstOrDefault(s => s.Id == dto.SubjectId);
        if (subject == null)
            return NotFound("A felhasználóhoz nincs hozzárendelve ez: {subject}.");

        user.Subjects.Remove(subject);
        await _db.SaveChangesAsync();
        return Ok("{Subject} eltávolítva.");
    }

    // ---------------------------------------------------------
    // LÉTREHOZÁS
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Admins)]
    [HttpPost("create-teacher")]
    public async Task<IActionResult> CreateTeacher(TeacherCreateDto dto)
    {
        var (user, error) = await BuildUserAsync(dto, Roles.Teacher);
        if (error != null) return error;

        var ous = await LoadOrganizationUnitsAsync(dto.OrganizationUnitIds);
        if (ous == null) return BadRequest("Ismeretlen vagy inaktív {organizationUnit}.");
        var subjects = await LoadSubjectsAsync(dto.SubjectIds);
        if (subjects == null) return BadRequest("Ismeretlen vagy inaktív {subject}.");

        user!.OrganizationUnits.AddRange(ous);
        user.Subjects.AddRange(subjects);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return Ok(new { Message = "{Teacher} létrehozva.", user.Id });
    }

    [Authorize(Roles = Roles.Admins)]
    [HttpPost("create-admin")]
    public async Task<IActionResult> CreateAdmin(AdminCreateDto dto)
    {
        var (user, error) = await BuildUserAsync(dto, Roles.Admin);
        if (error != null) return error;

        _db.Users.Add(user!);
        await _db.SaveChangesAsync();
        return Ok(new { Message = "Admin létrehozva.", user!.Id });
    }

    [Authorize(Roles = Roles.Staff)]
    [HttpPost("create-student")]
    public async Task<IActionResult> CreateStudent(StudentCreateDto dto)
    {
        var (user, error) = await BuildUserAsync(dto, Roles.Student);
        if (error != null) return error;

        if (dto.OrganizationUnitId is int ouId)
        {
            var ou = await _db.OrganizationUnits.FindAsync(ouId);
            if (ou == null || !ou.IsActive)
                return BadRequest("Ismeretlen vagy inaktív {organizationUnit}.");
            user!.PrimaryOrganizationUnitId = ou.Id;
        }

        var subjects = await LoadSubjectsAsync(dto.SubjectIds);
        if (subjects == null) return BadRequest("Ismeretlen vagy inaktív {subject}.");

        if (ActorRole == Roles.Teacher)
        {
            // Tanár csak a saját egységébe és saját tantárgyaival hozhat létre diákot
            var scope = await _access.GetTeacherScopeAsync(ActorId);
            if (dto.OrganizationUnitId is not int teacherOuId || !scope.OrganizationUnitIds.Contains(teacherOuId))
                return Forbidden("Létrehozáskor a hozzád rendelt {organizationUnitPlural} egyikét kell megadni.");
            if (subjects.Any(s => !scope.SubjectIds.Contains(s.Id)))
                return Forbidden("Csak a hozzád rendelt {subjectPlural} közül választhatsz.");
        }

        user!.Subjects.AddRange(subjects);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return Ok(new { Message = "{Student} létrehozva.", user.Id });
    }

    // ---------------------------------------------------------
    // MÓDOSÍTÁS
    // ---------------------------------------------------------
    [Authorize]
    [HttpPost("change-name")]
    public async Task<IActionResult> ChangeName(ChangeNameDto dto)
    {
        var target = await _db.Users.FindAsync(dto.UserId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyName(ActorRole, ActorId, target.Role, target.Id) ||
            !await _access.IsInActorScopeAsync(ActorRole, ActorId, target))
            return Forbidden("Nincs jogosultság a név módosításához.");

        target.Name = dto.NewName.Trim();
        await _db.SaveChangesAsync();
        return Ok("Név módosítva.");
    }

    [Authorize]
    [HttpPost("change-email")]
    public async Task<IActionResult> ChangeEmail(ChangeEmailDto dto)
    {
        var target = await _db.Users.FindAsync(dto.UserId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyEmail(ActorRole, ActorId, target.Role, target.Id))
            return Forbidden("Nincs jogosultság az email módosításához.");

        var email = EmailHelper.Normalize(dto.NewEmail);
        if (await _db.Users.AnyAsync(u => u.Email == email && u.Id != target.Id))
            return ConflictMessage("Ez az email cím már foglalt.");

        target.Email = email;
        await _db.SaveChangesAsync();
        return Ok("Email módosítva.");
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
    {
        var target = await _db.Users.FindAsync(dto.UserId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyPassword(ActorRole, ActorId, target.Role, target.Id) ||
            !await _access.IsInActorScopeAsync(ActorRole, ActorId, target))
            return Forbidden("Nincs jogosultság a jelszó módosításához.");

        // Saját jelszónál a régit is ellenőrizzük (ellopott token önmagában ne legyen elég)
        if (target.Id == ActorId &&
            (string.IsNullOrEmpty(dto.CurrentPassword) || !PasswordHelper.VerifyPassword(dto.CurrentPassword, target.PasswordHash)))
            return BadRequest("A jelenlegi jelszó hibás.");

        target.PasswordHash = PasswordHelper.HashPassword(dto.NewPassword);
        await _db.SaveChangesAsync();
        return Ok("Jelszó módosítva.");
    }

    [Authorize(Roles = Roles.Admins)]
    [HttpPost("change-role")]
    public async Task<IActionResult> ChangeRole(ChangeRoleDto dto)
    {
        var target = await _db.Users
            .Include(u => u.OrganizationUnits)
            .FirstOrDefaultAsync(u => u.Id == dto.UserId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!Roles.IsValid(dto.NewRole))
            return BadRequest("Ismeretlen szerepkör.");

        if (!PermissionService.CanModifyRole(ActorRole, ActorId, target.Role, target.Id, dto.NewRole))
            return Forbidden("Nincs jogosultság a szerepkör módosításához.");

        var newRole = Roles.Normalize(dto.NewRole);
        var wasStudent = target.Role == Roles.Student;
        var becomesStudent = newRole == Roles.Student;

        if (becomesStudent && !wasStudent)
        {
            // Lefokozás diákká: a tanári egység-hozzárendelések megszűnnek (különben megmaradna a hatóköre);
            // az elsődleges egységet újra be kell állítani.
            target.OrganizationUnits.Clear();
            target.PrimaryOrganizationUnitId = null;
        }
        else if (wasStudent && !becomesStudent && target.PrimaryOrganizationUnitId is int primaryOuId)
        {
            // Diákból tanár/admin: az eddigi osztálya a tanári egységei közé kerül
            var ou = await _db.OrganizationUnits.FindAsync(primaryOuId);
            if (ou != null && !target.OrganizationUnits.Any(o => o.Id == ou.Id))
                target.OrganizationUnits.Add(ou);
            target.PrimaryOrganizationUnitId = null;
        }

        target.Role = newRole;
        await _db.SaveChangesAsync();
        return Ok("Szerepkör módosítva.");
    }

    [Authorize(Roles = Roles.Staff)]
    [HttpPost("change-active")]
    public async Task<IActionResult> ChangeActive(ChangeUserActiveDto dto)
    {
        var target = await _db.Users.FindAsync(dto.UserId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyActive(ActorRole, ActorId, target.Role, target.Id) ||
            !await _access.IsInActorScopeAsync(ActorRole, ActorId, target))
            return Forbidden("Nincs jogosultság az aktív állapot módosításához.");

        target.IsActive = dto.IsActive;
        await _db.SaveChangesAsync();
        return Ok("Aktív állapot módosítva.");
    }

    // ---------------------------------------------------------
    // TÖRLÉS – csak eredmény és vizsga nélküli felhasználó (különben tiltani kell)
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Admins)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var target = await _db.Users
            .Include(u => u.OrganizationUnits)
            .Include(u => u.Subjects)
            .FirstOrDefaultAsync(u => u.Id == id);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanDeleteUser(ActorRole, ActorId, target.Role, target.Id))
            return Forbidden("Nincs jogosultság a felhasználó törléséhez.");

        if (await _db.ExamAttempts.AnyAsync(a => a.StudentId == id))
            return ConflictMessage("A felhasználónak vannak vizsgaeredményei, ezért nem törölhető (az eredmények elvesznének). Tiltsd le helyette.");

        if (await _db.Exams.AnyAsync(e => e.CreatorId == id))
            return ConflictMessage("A felhasználó vizsgákat hozott létre, ezért nem törölhető. Tiltsd le helyette.");

        target.OrganizationUnits.Clear();
        target.Subjects.Clear();
        _db.Users.Remove(target);
        await _db.SaveChangesAsync();

        return Ok(new { Message = "Felhasználó törölve.", Id = id });
    }

    // ---------------------------------------------------------
    // LISTÁZÁS
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpGet("list")]
    public async Task<IActionResult> ListUsers(
        string? role,
        int? ouId,
        int? subjectId,
        bool? active,
        string? q = null,
        int page = 1,
        int pageSize = 20,
        string sort = "name")
    {
        (page, pageSize) = NormalizePaging(page, pageSize);

        var query = _db.Users.AsNoTracking().AsQueryable();

        // Tanár: a saját egységeiben lévő felhasználók, plusz a még be nem sorolt diákok (aktiváláshoz)
        if (ActorRole == Roles.Teacher)
        {
            var teacherOuIds = (await _access.GetTeacherScopeAsync(ActorId)).OrganizationUnitIds.ToList();
            query = query.Where(u =>
                (u.PrimaryOrganizationUnitId != null && teacherOuIds.Contains(u.PrimaryOrganizationUnitId.Value)) ||
                (u.Role == Roles.Student && u.PrimaryOrganizationUnitId == null) ||
                u.OrganizationUnits.Any(o => teacherOuIds.Contains(o.Id)));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            var normalizedRole = Roles.Normalize(role);
            query = query.Where(u => u.Role == normalizedRole);
        }

        if (ouId.HasValue)
            query = query.Where(u => u.PrimaryOrganizationUnitId == ouId.Value || u.OrganizationUnits.Any(o => o.Id == ouId.Value));

        if (subjectId.HasValue)
            query = query.Where(u => u.Subjects.Any(s => s.Id == subjectId.Value));

        if (active.HasValue)
            query = query.Where(u => u.IsActive == active.Value);

        // Keresés névben vagy e-mailben
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = "%" + q.Trim().Replace("%", "").Replace("_", "") + "%";
            query = query.Where(u => EF.Functions.Like(u.Name, pattern) || EF.Functions.Like(u.Email, pattern));
        }

        query = sort.Trim().ToLowerInvariant() switch
        {
            "email" => query.OrderBy(u => u.Email),
            "role" => query.OrderBy(u => u.Role).ThenBy(u => u.Name),
            "active" => query.OrderBy(u => u.IsActive).ThenBy(u => u.Name),
            _ => query.OrderBy(u => u.Name)
        };

        var totalCount = await query.CountAsync();
        var users = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.Name,
                u.Email,
                u.Role,
                u.IsActive,
                PrimaryOU = u.PrimaryOrganizationUnit != null
                    ? new { u.PrimaryOrganizationUnit.Id, u.PrimaryOrganizationUnit.Name }
                    : null,
                OrganizationUnits = u.OrganizationUnits.Select(o => new { o.Id, o.Name }).ToList(),
                Subjects = u.Subjects.Select(s => new { s.Id, s.Name }).ToList()
            })
            .ToListAsync();

        return Ok(new { TotalCount = totalCount, Page = page, PageSize = pageSize, Items = users });
    }

    // ---------------------------------------------------------
    // Segédfüggvények
    // ---------------------------------------------------------
    private async Task<(User? User, IActionResult? Error)> BuildUserAsync(UserCreateBaseDto dto, string role)
    {
        var email = EmailHelper.Normalize(dto.Email);
        if (await _db.Users.AnyAsync(u => u.Email == email))
            return (null, ConflictMessage("Ezzel az email címmel már létezik felhasználó."));

        return (new User
        {
            Name = dto.Name.Trim(),
            Email = email,
            Role = role,
            PasswordHash = PasswordHelper.HashPassword(dto.Password),
            IsActive = true
        }, null);
    }

    /// <summary>A megadott, aktív egységek; null, ha valamelyik nem létezik vagy inaktív.</summary>
    private async Task<List<OrganizationUnit>?> LoadOrganizationUnitsAsync(List<int>? ids)
    {
        var distinct = (ids ?? new List<int>()).Distinct().ToList();
        if (distinct.Count == 0) return new List<OrganizationUnit>();
        var found = await _db.OrganizationUnits.Where(o => distinct.Contains(o.Id) && o.IsActive).ToListAsync();
        return found.Count == distinct.Count ? found : null;
    }

    /// <summary>A megadott, aktív tantárgyak; null, ha valamelyik nem létezik vagy inaktív.</summary>
    private async Task<List<Subject>?> LoadSubjectsAsync(List<int>? ids)
    {
        var distinct = (ids ?? new List<int>()).Distinct().ToList();
        if (distinct.Count == 0) return new List<Subject>();
        var found = await _db.Subjects.Where(s => distinct.Contains(s.Id) && s.IsActive).ToListAsync();
        return found.Count == distinct.Count ? found : null;
    }
}
