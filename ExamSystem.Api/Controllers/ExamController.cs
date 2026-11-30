using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using ExamSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

public class ExamController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly AccessService _access;

    public ExamController(AppDbContext db, AccessService access)
    {
        _db = db;
        _access = access;
    }

    // ---------------------------------------------------------
    // LIST EXAMS (tanár: csak a saját egység + tantárgy vizsgái)
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpGet("list")]
    public async Task<IActionResult> ListExams(
        int? ouId,
        int? subjectId,
        bool? active,
        int page = 1,
        int pageSize = 20,
        string sort = "start")
    {
        (page, pageSize) = NormalizePaging(page, pageSize);

        var query = await _access.ScopeExamsAsync(_db.Exams.AsNoTracking(), ActorRole, ActorId);

        if (ouId.HasValue)
            query = query.Where(e => e.OrganizationUnitId == ouId.Value);
        if (subjectId.HasValue)
            query = query.Where(e => e.SubjectId == subjectId.Value);
        if (active.HasValue)
            query = query.Where(e => e.IsActive == active.Value);

        query = sort.Trim().ToLowerInvariant() switch
        {
            "name" => query.OrderBy(e => e.Name),
            "subject" => query.OrderBy(e => e.Subject!.Name).ThenBy(e => e.StartTime),
            "ou" => query.OrderBy(e => e.OrganizationUnit!.Name).ThenBy(e => e.StartTime),
            "end" => query.OrderBy(e => e.EndTime),
            _ => query.OrderBy(e => e.StartTime)
        };

        var totalCount = await query.CountAsync();
        var exams = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.StartTime,
                e.EndTime,
                e.IsActive,
                e.DurationMinutes,
                Subject = new { e.Subject!.Id, e.Subject.Name },
                OrganizationUnit = new { e.OrganizationUnit!.Id, e.OrganizationUnit.Name },
                Creator = new { e.Creator!.Id, e.Creator.Name },
                QuestionCount = e.Questions.Count,
                AttemptCount = e.Attempts.Count
            })
            .ToListAsync();

        return Ok(new { TotalCount = totalCount, Page = page, PageSize = pageSize, Items = exams });
    }

    // ---------------------------------------------------------
    // AVAILABLE EXAMS (diák: saját egység + saját tantárgy, aktív, még nem járt le)
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Student)]
    [HttpGet("available")]
    public async Task<IActionResult> ListAvailableExams()
    {
        var studentId = ActorId;
        var student = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => new { u.PrimaryOrganizationUnitId, SubjectIds = u.Subjects.Select(s => s.Id).ToList() })
            .FirstOrDefaultAsync();

        if (student?.PrimaryOrganizationUnitId == null)
            return Ok(Array.Empty<object>());

        var now = DateTime.UtcNow;
        var exams = await _db.Exams
            .AsNoTracking()
            .Where(e => e.IsActive &&
                        e.OrganizationUnit!.IsActive &&
                        e.Subject!.IsActive &&
                        (e.EndTime >= now ||
                         _db.ExamMakeups.Any(m => m.ExamId == e.Id && m.StudentId == studentId && m.AvailableUntil >= now)) &&
                        e.OrganizationUnitId == student.PrimaryOrganizationUnitId &&
                        student.SubjectIds.Contains(e.SubjectId))
            .OrderBy(e => e.StartTime)
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.StartTime,
                e.EndTime,
                e.DurationMinutes,
                MakeupUntil = _db.ExamMakeups
                    .Where(m => m.ExamId == e.Id && m.StudentId == studentId)
                    .Select(m => (DateTime?)m.AvailableUntil)
                    .FirstOrDefault(),
                Subject = new { e.Subject!.Id, e.Subject.Name },
                OrganizationUnit = new { e.OrganizationUnit!.Id, e.OrganizationUnit.Name },
                QuestionCount = e.Questions.Count,
                MyAttempt = e.Attempts
                    .Where(a => a.StudentId == studentId)
                    .Select(a => new { a.Id, a.Status, a.TotalScore, a.MaxScore })
                    .FirstOrDefault()
            })
            .ToListAsync();

        return Ok(exams);
    }

    // ---------------------------------------------------------
    // GET EXAM DETAILS
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetExam(int id)
    {
        var exam = await _db.Exams
            .AsNoTracking()
            .Include(e => e.Subject)
            .Include(e => e.OrganizationUnit)
            .Include(e => e.Creator)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (exam == null)
            return NotFound("Vizsga nem található.");

        if (!await _access.CanManageExamAsync(ActorRole, ActorId, exam))
            return Forbidden("Nincs jogosultság ehhez a vizsgához.");

        return Ok(new
        {
            exam.Id,
            exam.Name,
            exam.StartTime,
            exam.EndTime,
            exam.IsActive,
            exam.DurationMinutes,
            Subject = new { exam.Subject!.Id, exam.Subject.Name },
            OrganizationUnit = new { exam.OrganizationUnit!.Id, exam.OrganizationUnit.Name },
            Creator = new { exam.Creator!.Id, exam.Creator.Name },
            QuestionCount = await _db.Questions.CountAsync(q => q.ExamId == id),
            AttemptCount = await _db.ExamAttempts.CountAsync(a => a.ExamId == id)
        });
    }

    // ---------------------------------------------------------
    // CREATE EXAM
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpPost("create")]
    public async Task<IActionResult> CreateExam(CreateExamDto dto)
    {
        var error = await ValidateExamDataAsync(dto);
        if (error != null) return error;

        var creator = await _db.Users.FindAsync(ActorId);
        if (creator == null || !creator.IsActive)
            return Forbidden("A felhasználó inaktív, ezért nem hozhat létre vizsgát.");

        var exam = new Exam
        {
            Name = dto.Name.Trim(),
            SubjectId = dto.SubjectId,
            OrganizationUnitId = dto.OrganizationUnitId,
            CreatorId = creator.Id,
            StartTime = dto.StartTime,
            EndTime = dto.EndTime,
            IsActive = dto.IsActive,
            DurationMinutes = dto.DurationMinutes
        };

        _db.Exams.Add(exam);
        await _db.SaveChangesAsync();

        return Ok(ToSummary(exam));
    }

    // ---------------------------------------------------------
    // UPDATE EXAM
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpPut("update")]
    public async Task<IActionResult> UpdateExam(UpdateExamDto dto)
    {
        var exam = await _db.Exams.FindAsync(dto.Id);
        if (exam == null)
            return NotFound("Vizsga nem található.");

        if (!await _access.CanManageExamAsync(ActorRole, ActorId, exam))
            return Forbidden("Nincs jogosultság a vizsga módosításához.");

        // Elkezdett vizsga nem tehető át másik egységbe / tantárgyba (a kitöltők más osztályhoz tartoznának).
        // A név, az időpontok és az aktív állapot továbbra is módosítható.
        if ((dto.OrganizationUnitId != exam.OrganizationUnitId || dto.SubjectId != exam.SubjectId) &&
            await _db.ExamAttempts.AnyAsync(a => a.ExamId == exam.Id))
            return ConflictMessage("A vizsgát már elkezdték, ezért a(z) {organizationUnit} és a(z) {subject} nem módosítható.");

        var error = await ValidateExamDataAsync(dto);
        if (error != null) return error;

        exam.Name = dto.Name.Trim();
        exam.SubjectId = dto.SubjectId;
        exam.OrganizationUnitId = dto.OrganizationUnitId;
        exam.StartTime = dto.StartTime;
        exam.EndTime = dto.EndTime;
        exam.IsActive = dto.IsActive;
        exam.DurationMinutes = dto.DurationMinutes;

        await _db.SaveChangesAsync();
        return Ok(ToSummary(exam));
    }

    // ---------------------------------------------------------
    // CHANGE EXAM ACTIVE STATE
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpPost("change-active")]
    public async Task<IActionResult> ChangeExamActive(ChangeActiveDto dto)
    {
        var exam = await _db.Exams.FindAsync(dto.Id);
        if (exam == null)
            return NotFound("Vizsga nem található.");

        if (!await _access.CanManageExamAsync(ActorRole, ActorId, exam))
            return Forbidden("Nincs jogosultság a vizsga állapotának módosításához.");

        exam.IsActive = dto.IsActive;
        await _db.SaveChangesAsync();

        return Ok(new { exam.Id, exam.Name, exam.IsActive });
    }

    // ---------------------------------------------------------
    // DELETE EXAM (csak ha még senki nem kezdte el – különben inaktiválni kell)
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteExam(int id)
    {
        var exam = await _db.Exams.FindAsync(id);
        if (exam == null)
            return NotFound("Vizsga nem található.");

        if (!await _access.CanManageExamAsync(ActorRole, ActorId, exam))
            return Forbidden("Nincs jogosultság a vizsga törléséhez.");

        if (await _db.ExamAttempts.AnyAsync(a => a.ExamId == id))
            return ConflictMessage("A vizsgát már elkezdték, ezért nem törölhető (az eredmények elvesznének). Inaktiváld helyette.");

        _db.Exams.Remove(exam);
        await _db.SaveChangesAsync();

        return Ok(new { Message = "Vizsga törölve.", Id = id });
    }

    // ---------------------------------------------------------
    // Segédfüggvények
    // ---------------------------------------------------------
    private async Task<IActionResult?> ValidateExamDataAsync(CreateExamDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return BadRequest("A vizsga neve kötelező.");

        if (dto.EndTime <= dto.StartTime)
            return BadRequest("A záró időnek nagyobbnak kell lennie a kezdő időnél.");

        var subject = await _db.Subjects.FindAsync(dto.SubjectId);
        if (subject == null)
            return NotFound("{Subject} nem található.");
        if (!subject.IsActive)
            return BadRequest("A kiválasztott {subject} inaktív.");

        var ou = await _db.OrganizationUnits.FindAsync(dto.OrganizationUnitId);
        if (ou == null)
            return NotFound("{OrganizationUnit} nem található.");
        if (!ou.IsActive)
            return BadRequest("A kiválasztott {organizationUnit} inaktív.");

        if (!await _access.CanManageExamAsync(ActorRole, ActorId, dto.OrganizationUnitId, dto.SubjectId))
            return Forbidden("{Teacher} csak a hozzá rendelt {organizationUnit} és {subject} vizsgáit kezelheti.");

        return null;
    }

    private static object ToSummary(Exam exam) => new
    {
        exam.Id,
        exam.Name,
        exam.StartTime,
        exam.EndTime,
        exam.IsActive,
        exam.DurationMinutes,
        exam.SubjectId,
        exam.OrganizationUnitId,
        exam.CreatorId
    };
}
