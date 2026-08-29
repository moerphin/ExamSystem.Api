using ExamSystem.Api.Data;
using ExamSystem.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExamController : ControllerBase
{
    private readonly AppDbContext _db;

    public ExamController(AppDbContext db)
    {
        _db = db;
    }

    private string ActorRole => User.FindFirst(System.Security.Claims.ClaimTypes.Role)!.Value;
    private int ActorId => int.Parse(User.FindFirst("UserId")!.Value);

    // ---------------------------------------------------------
    // LIST EXAMS
    // Admin → mindent lát
    // Teacher → csak saját OU + saját tantárgy vizsgáit látja
    // ---------------------------------------------------------
    [Authorize(Roles = "admin,superadmin,teacher")]
    [HttpGet("list")]
    public IActionResult ListExams(
        int? ouId,
        int? subjectId,
        bool? active,
        int page = 1,
        int pageSize = 20,
        string sort = "start"
    )
    {
        var query = _db.Exams
            .Include(e => e.Subject)
            .Include(e => e.OrganizationUnit)
            .Include(e => e.Creator)
            .AsQueryable();

        // ---------------------------------------------------------
        // TEACHER SZŰRÉS: csak saját OU + saját tantárgy
        // ---------------------------------------------------------
        if (ActorRole == "teacher")
        {
            var teacher = _db.Users
                .Include(t => t.OrganizationUnits)
                .Include(t => t.Subjects)
                .FirstOrDefault(t => t.Id == ActorId);

            if (teacher == null)
                return Unauthorized("Teacher nem található.");

            var teacherOuIds = teacher.OrganizationUnits.Select(ou => ou.Id).ToList();
            var teacherSubjectIds = teacher.Subjects.Select(s => s.Id).ToList();

            query = query.Where(e =>
                teacherOuIds.Contains(e.OrganizationUnitId) &&
                teacherSubjectIds.Contains(e.SubjectId)
            );
        }

        // ---------------------------------------------------------
        // OU SZŰRÉS
        // ---------------------------------------------------------
        if (ouId.HasValue)
            query = query.Where(e => e.OrganizationUnitId == ouId.Value);

        // ---------------------------------------------------------
        // TANTÁRGY SZŰRÉS
        // ---------------------------------------------------------
        if (subjectId.HasValue)
            query = query.Where(e => e.SubjectId == subjectId.Value);

        // ---------------------------------------------------------
        // ACTIVE / INACTIVE SZŰRÉS
        // ---------------------------------------------------------
        if (active.HasValue)
            query = query.Where(e => e.IsActive == active.Value);

        // ---------------------------------------------------------
        // SORTING
        // ---------------------------------------------------------
        query = sort switch
        {
            "name" => query.OrderBy(e => e.Name),
            "subject" => query.OrderBy(e => e.Subject.Name),
            "ou" => query.OrderBy(e => e.OrganizationUnit.Name),
            "start" => query.OrderBy(e => e.StartTime),
            "end" => query.OrderBy(e => e.EndTime),
            _ => query.OrderBy(e => e.StartTime)
        };

        // ---------------------------------------------------------
        // PAGING
        // ---------------------------------------------------------
        var totalCount = query.Count();
        var exams = query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.StartTime,
                e.EndTime,
                e.IsActive,

                Subject = new { e.Subject.Id, e.Subject.Name },
                OrganizationUnit = new { e.OrganizationUnit.Id, e.OrganizationUnit.Name },
                Creator = new { e.Creator.Id, e.Creator.Name }
            })
            .ToList();

        return Ok(new
        {
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            Items = exams
        });
    }
}
