using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using ExamSystem.Api.Utils;
using ExamSystem.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UserController : ControllerBase
{
    private readonly AppDbContext _db;

    public UserController(AppDbContext db)
    {
        _db = db;
    }

    private string ActorRole => User.FindFirst(System.Security.Claims.ClaimTypes.Role)!.Value;
    private int ActorId => int.Parse(User.FindFirst("UserId")!.Value);

    [Authorize(Roles = "admin,superadmin,teacher")]
    [HttpPost("assign-organization")]
    public IActionResult AssignOrganization(AssignOrganizationDto dto)
    {
        if (!PermissionService.CanAssignOrganization(ActorRole))
            return Unauthorized("Nincs jogosultság szervezet hozzárendeléséhez.");

        var user = _db.Users
            .Include(u => u.OrganizationUnits)
            .FirstOrDefault(u => u.Id == dto.UserId);

        if (user == null)
            return NotFound("Felhasználó nem található.");

        if (user.Role == "superadmin")
            return BadRequest("Superadmin nem rendelhető szervezethez.");

        var ou = _db.OrganizationUnits.Find(dto.OrganizationUnitId);
        if (ou == null)
            return NotFound("Szervezet nem található.");

        // STUDENT → csak 1 OU
        if (user.Role == "student")
        {
            user.PrimaryOrganizationUnitId = ou.Id;
            _db.SaveChanges();
            return Ok("Szervezet hozzárendelve a diákhoz.");
        }

        // TEACHER / ADMIN → több OU is lehet
        if (!user.OrganizationUnits.Contains(ou))
            user.OrganizationUnits.Add(ou);

        _db.SaveChanges();
        return Ok("Szervezet hozzárendelve.");
    }

    [Authorize(Roles = "admin,superadmin,teacher")]
    [HttpPost("assign-subject")]
    public IActionResult AssignSubject(AssignSubjectDto dto)
    {
        if (!PermissionService.CanAssignSubject(ActorRole))
            return Unauthorized("Nincs jogosultság tantárgy hozzárendeléséhez.");

        var user = _db.Users
            .Include(u => u.Subjects)
            .FirstOrDefault(u => u.Id == dto.UserId);

        if (user == null)
            return NotFound("Felhasználó nem található.");

        var subject = _db.Subjects.Find(dto.SubjectId);
        if (subject == null)
            return NotFound("Tantárgy nem található.");

        if (!user.Subjects.Contains(subject))
            user.Subjects.Add(subject);

        _db.SaveChanges();
        return Ok("Tantárgy hozzárendelve.");
    }


    [Authorize(Roles = "admin,superadmin")]
    [HttpPost("create-teacher")]
    public IActionResult CreateTeacher(TeacherCreateDto dto)
    {
        // email egyediség
        if (_db.Users.Any(u => u.Email == dto.Email))
            return BadRequest("Ezzel az email címmel már létezik felhasználó.");

        if (!PermissionService.CanCreateTeacher(ActorRole))
        return Unauthorized("Nincs jogosultság tanár létrehozásához.");

        var user = new User
        {
            Name = dto.Name,
            Email = dto.Email,
            Role = "teacher",
            PasswordHash = PasswordHelper.HashPassword(dto.Password),
            IsActive = true
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        return Ok("Tanár létrehozva.");
    }

    [Authorize(Roles = "admin,superadmin")]
    [HttpPost("create-admin")]
    public IActionResult CreateAdmin(AdminCreateDto dto)
    {
        // email egyediség
        if (_db.Users.Any(u => u.Email == dto.Email))
            return BadRequest("Ezzel az email címmel már létezik felhasználó.");

        if (!PermissionService.CanCreateAdmin(ActorRole))
        return Unauthorized("Nincs jogosultság admin létrehozásához.");

        var user = new User
        {
            Name = dto.Name,
            Email = dto.Email,
            Role = "admin",
            PasswordHash = PasswordHelper.HashPassword(dto.Password),
            IsActive = true
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        return Ok("Admin létrehozva.");
    }

    [Authorize(Roles = "admin,superadmin,teacher")]
    [HttpPost("create-student")]
    public IActionResult CreateStudent(StudentCreateDto dto)
    {
        // email egyediség
        if (_db.Users.Any(u => u.Email == dto.Email))
            return BadRequest("Ezzel az email címmel már létezik felhasználó.");

        if (!PermissionService.CanCreateStudent(ActorRole))
        return Unauthorized("Nincs jogosultság diák létrehozásához.");

        var user = new User
        {
            Name = dto.Name,
            Email = dto.Email,
            Role = "student",
            PasswordHash = PasswordHelper.HashPassword(dto.Password),
            IsActive = true
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        return Ok("Diák létrehozva.");
    }

    [Authorize]
    [HttpPost("change-name")]
    public IActionResult ChangeName(int userId, string newName)
    {
        var target = _db.Users.FirstOrDefault(u => u.Id == userId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyName(ActorRole, target.Role))
            return Unauthorized("Nincs jogosultság a név módosításához.");

        target.Name = newName;
        _db.SaveChanges();

        return Ok("Név módosítva.");
    }

    [Authorize]
    [HttpPost("change-email")]
    public IActionResult ChangeEmail(int userId, string newEmail)
    {
        var target = _db.Users.FirstOrDefault(u => u.Id == userId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyEmail(ActorRole, target.Role))
            return Unauthorized("Nincs jogosultság az email módosításához.");

        if (_db.Users.Any(u => u.Email == newEmail))
            return BadRequest("Ez az email már foglalt.");

        target.Email = newEmail;
        _db.SaveChanges();

        return Ok("Email módosítva.");
    }

    [Authorize]
    [HttpPost("change-password")]
    public IActionResult ChangePassword(int userId, string newPassword)
    {
        var target = _db.Users.FirstOrDefault(u => u.Id == userId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyPassword(ActorRole, target.Role))
            return Unauthorized("Nincs jogosultság a jelszó módosításához.");

        target.PasswordHash = PasswordHelper.HashPassword(newPassword);
        _db.SaveChanges();

        return Ok("Jelszó módosítva.");
    }

    [Authorize]
    [HttpPost("change-role")]
    public IActionResult ChangeRole(int userId, string newRole)
    {
        var target = _db.Users.FirstOrDefault(u => u.Id == userId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyRole(ActorRole, target.Role))
            return Unauthorized("Nincs jogosultság a szerepkör módosításához.");

        target.Role = newRole;
        _db.SaveChanges();

        return Ok("Szerepkör módosítva.");
    }

    [Authorize]
    [HttpPost("change-active")]
    public IActionResult ChangeActive(int userId, bool isActive)
    {
        var target = _db.Users.FirstOrDefault(u => u.Id == userId);
        if (target == null) return NotFound("Felhasználó nem található.");

        if (!PermissionService.CanModifyActive(ActorRole, target.Role))
            return Unauthorized("Nincs jogosultság az aktív állapot módosításához.");

        target.IsActive = isActive;
        _db.SaveChanges();

        return Ok("Aktív állapot módosítva.");
    }
   [Authorize(Roles = "admin,superadmin,teacher")]
    [HttpGet("list")]
    public IActionResult ListUsers(
        string? role,
        int? ouId,
        int? subjectId,
        bool? active,
        int page = 1,
        int pageSize = 20,
        string sort = "name"
    )
    {
        var query = _db.Users
            .Include(u => u.PrimaryOrganizationUnit)
            .Include(u => u.OrganizationUnits)
            .Include(u => u.Subjects)
            .AsQueryable();

        // ---------------------------------------------------------
        // TEACHER: csak saját OU-ban lévő usereket láthat
        // ---------------------------------------------------------
        if (ActorRole == "teacher")
        {
            // Teacher OU-k betöltése
            var teacher = _db.Users
                .Include(t => t.OrganizationUnits)
                .FirstOrDefault(t => t.Id == ActorId);

            if (teacher == null)
                return Unauthorized("Teacher nem található.");

            var teacherOuIds = teacher.OrganizationUnits.Select(ou => ou.Id).ToList();

            query = query.Where(u =>
                // Student → Primary OU
                (u.PrimaryOrganizationUnitId != null &&
                teacherOuIds.Contains(u.PrimaryOrganizationUnitId.Value))

                ||

                // Teacher/Admin → több OU
                u.OrganizationUnits.Any(ou => teacherOuIds.Contains(ou.Id))
            );
        }

        // ---------------------------------------------------------
        // ROLE SZŰRÉS
        // ---------------------------------------------------------
        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => u.Role == role);

        // ---------------------------------------------------------
        // OU SZŰRÉS
        // ---------------------------------------------------------
        if (ouId.HasValue)
        {
            query = query.Where(u =>
                u.PrimaryOrganizationUnitId == ouId.Value ||
                u.OrganizationUnits.Any(ou => ou.Id == ouId.Value)
            );
        }

        // ---------------------------------------------------------
        // TANTÁRGY SZŰRÉS
        // ---------------------------------------------------------
        if (subjectId.HasValue)
        {
            query = query.Where(u =>
                u.Subjects.Any(s => s.Id == subjectId.Value)
            );
        }

        // ---------------------------------------------------------
        // ACTIVE / INACTIVE SZŰRÉS
        // ---------------------------------------------------------
        if (active.HasValue)
            query = query.Where(u => u.IsActive == active.Value);

        // ---------------------------------------------------------
        // SORTING
        // ---------------------------------------------------------
        query = sort switch
        {
            "name" => query.OrderBy(u => u.Name),
            "email" => query.OrderBy(u => u.Email),
            "role" => query.OrderBy(u => u.Role),
            "active" => query.OrderBy(u => u.IsActive),
            _ => query.OrderBy(u => u.Name)
        };

        // ---------------------------------------------------------
        // PAGING
        // ---------------------------------------------------------
        var totalCount = query.Count();
        var users = query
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

                OrganizationUnits = u.OrganizationUnits
                    .Select(ou => new { ou.Id, ou.Name })
                    .ToList(),

                Subjects = u.Subjects
                    .Select(s => new { s.Id, s.Name })
                    .ToList()
            })
            .ToList();

        return Ok(new
        {
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            Items = users
        });
    }
}
