using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

// Tantárgy felhasználóhoz rendelése: POST /api/user/assign-subject
public class SubjectController : ApiControllerBase
{
    private readonly AppDbContext _db;

    public SubjectController(AppDbContext db)
    {
        _db = db;
    }

    [Authorize(Roles = Roles.Admins)]
    [HttpPost("create")]
    public async Task<IActionResult> CreateSubject(NamedItemCreateDto dto)
    {
        var name = dto.Name.Trim();
        if (await _db.Subjects.AnyAsync(s => s.Name == name))
            return ConflictMessage("Már létezik ilyen nevű {subject}.");

        var subject = new Subject { Name = name, IsActive = true };
        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync();

        return Ok(new { subject.Id, subject.Name, subject.IsActive });
    }

    [Authorize(Roles = Roles.Admins)]
    [HttpPost("update")]
    public async Task<IActionResult> UpdateSubject(NamedItemUpdateDto dto)
    {
        var subject = await _db.Subjects.FindAsync(dto.Id);
        if (subject == null)
            return NotFound("{Subject} nem található.");

        var name = dto.Name.Trim();
        if (await _db.Subjects.AnyAsync(s => s.Name == name && s.Id != dto.Id))
            return ConflictMessage("Már létezik ilyen nevű {subject}.");

        subject.Name = name;
        await _db.SaveChangesAsync();

        return Ok(new { subject.Id, subject.Name, subject.IsActive });
    }

    [Authorize(Roles = Roles.Admins)]
    [HttpPost("change-active")]
    public async Task<IActionResult> ChangeSubjectActive(ChangeActiveDto dto)
    {
        var subject = await _db.Subjects.FindAsync(dto.Id);
        if (subject == null)
            return NotFound("{Subject} nem található.");

        subject.IsActive = dto.IsActive;
        await _db.SaveChangesAsync();

        return Ok(new { subject.Id, subject.Name, subject.IsActive });
    }

    [Authorize]
    [HttpGet("list")]
    public async Task<IActionResult> ListSubjects()
    {
        var list = await _db.Subjects
            .OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Name, s.IsActive })
            .ToListAsync();

        return Ok(list);
    }
}
