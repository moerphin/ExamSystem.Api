using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using ExamSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SubjectController : ControllerBase
{
    private readonly AppDbContext _db;

    public SubjectController(AppDbContext db)
    {
        _db = db;
    }

    private string ActorRole => User.FindFirst(System.Security.Claims.ClaimTypes.Role)!.Value;

    // -------------------------------------------------------
    // 1. SUBJECT LÉTREHOZÁSA
    // -------------------------------------------------------
    [Authorize]
    [HttpPost("create")]
    public IActionResult CreateSubject(SubjectCreateDto dto)
    {
        if (!PermissionService.CanCreateSubject(ActorRole))
            return Unauthorized("Nincs jogosultság tantárgy létrehozásához.");

        var subject = new Subject
        {
            Name = dto.Name,
            IsActive = true
        };

        _db.Subjects.Add(subject);
        _db.SaveChanges();

        return Ok("Tantárgy létrehozva.");
    }

    // -------------------------------------------------------
    // 2. SUBJECT MÓDOSÍTÁSA
    // -------------------------------------------------------
    [Authorize]
    [HttpPost("update")]
    public IActionResult UpdateSubject(SubjectUpdateDto dto)
    {
        if (!PermissionService.CanModifySubject(ActorRole))
            return Unauthorized("Nincs jogosultság tantárgy módosításához.");

        var subject = _db.Subjects.FirstOrDefault(s => s.Id == dto.Id);
        if (subject == null)
            return NotFound("Tantárgy nem található.");

        subject.Name = dto.Name;
        _db.SaveChanges();

        return Ok("Tantárgy módosítva.");
    }

    // -------------------------------------------------------
    // 3. SUBJECT AKTIVÁLÁSA / INAKTIVÁLÁSA
    // -------------------------------------------------------
    [Authorize]
    [HttpPost("change-active")]
    public IActionResult ChangeSubjectActive(SubjectActiveChangeDto dto)
    {
        if (!PermissionService.CanChangeSubjectActive(ActorRole))
            return Unauthorized("Nincs jogosultság tantárgy aktív állapotának módosításához.");

        var subject = _db.Subjects.FirstOrDefault(s => s.Id == dto.Id);
        if (subject == null)
            return NotFound("Tantárgy nem található.");

        subject.IsActive = dto.IsActive;
        _db.SaveChanges();

        return Ok("Tantárgy aktív állapota módosítva.");
    }

    // -------------------------------------------------------
    // 4. SUBJECT LISTÁZÁSA
    // -------------------------------------------------------
    [Authorize]
    [HttpGet("list")]
    public IActionResult ListSubjects()
    {
        if (!PermissionService.CanListSubject(ActorRole))
            return Unauthorized("Nincs jogosultság tantárgyak listázásához.");

        var list = _db.Subjects
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.IsActive
            })
            .ToList();

        return Ok(list);
    }

    // -------------------------------------------------------
    // 5. SUBJECT HOZZÁRENDELÉSE FELHASZNÁLÓHOZ
    // -------------------------------------------------------
    [Authorize]
    [HttpPost("assign")]
    public IActionResult AssignSubjectToUser(int subjectId, int userId)
    {
        if (ActorRole is not ("Teacher" or "Admin" or "SuperAdmin"))
            return Unauthorized("Nincs jogosultság tantárgy hozzárendeléséhez.");

        var subject = _db.Subjects.FirstOrDefault(s => s.Id == subjectId);
        if (subject == null)
            return NotFound("Tantárgy nem található.");

        var user = _db.Users.FirstOrDefault(u => u.Id == userId);
        if (user == null)
            return NotFound("Felhasználó nem található.");

        if (!subject.Users.Contains(user))
            subject.Users.Add(user);

        _db.SaveChanges();

        return Ok("Tantárgy hozzárendelve a felhasználóhoz.");
    }
}
