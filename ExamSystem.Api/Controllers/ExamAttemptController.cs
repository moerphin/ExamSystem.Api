using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using ExamSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

public class ExamAttemptController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly AccessService _access;

    public ExamAttemptController(AppDbContext db, AccessService access)
    {
        _db = db;
        _access = access;
    }

    // ---------------------------------------------------------
    // START EXAM ATTEMPT
    // Ha már van folyamatban lévő kitöltés, azt adja vissza (folytatás).
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Student)]
    [HttpPost("start")]
    public async Task<IActionResult> StartExamAttempt(CreateExamAttemptDto dto)
    {
        var exam = await _db.Exams.Include(e => e.Questions).FirstOrDefaultAsync(e => e.Id == dto.ExamId);
        if (exam == null)
            return NotFound("Vizsga nem található.");

        if (!await _access.StudentCanTakeExamAsync(ActorId, exam))
            return Forbidden("Ez a vizsga nem a te osztályodhoz vagy tantárgyadhoz tartozik.");

        var existing = await _db.ExamAttempts.FirstOrDefaultAsync(a => a.ExamId == exam.Id && a.StudentId == ActorId);
        if (existing != null)
        {
            if (existing.Status == AttemptStatus.InProgress && DateTime.UtcNow <= exam.EndTime)
                return Ok(ToSummary(existing, resumed: true));

            return ConflictMessage("Ezt a vizsgát már megírtad.");
        }

        if (!exam.IsActive)
            return BadRequest("A vizsga jelenleg nem aktív.");

        var now = DateTime.UtcNow;
        if (now < exam.StartTime || now > exam.EndTime)
            return BadRequest("A vizsga nem a megfelelő időben vehető fel.");

        if (exam.Questions.Count == 0)
            return BadRequest("A vizsgához még nincsenek kérdések.");

        var attempt = new ExamAttempt
        {
            ExamId = exam.Id,
            StudentId = ActorId,
            StartedAt = now,
            Status = AttemptStatus.InProgress,
            MaxScore = exam.Questions.Sum(q => q.MaxPoints)
        };

        _db.ExamAttempts.Add(attempt);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Párhuzamos dupla kattintás: az egyedi index (ExamId, StudentId) megfogta
            return ConflictMessage("Ezt a vizsgát már elkezdted.");
        }

        return Ok(ToSummary(attempt, resumed: false));
    }

    // ---------------------------------------------------------
    // GET EXAM ATTEMPT DETAILS
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Everyone)]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetExamAttempt(int id)
    {
        var attempt = await LoadAttemptWithDetailsAsync(id);
        if (attempt == null)
            return NotFound("Vizsga kitöltés nem található.");

        if (ActorRole == Roles.Student)
        {
            if (attempt.StudentId != ActorId)
                return Forbidden("Ez nem a te vizsgád.");
        }
        else if (!await _access.CanManageExamAsync(ActorRole, ActorId, attempt.Exam!))
        {
            return Forbidden("Nincs jogosultság ehhez a vizsgához.");
        }

        if (FinalizeIfExpired(attempt))
            await _db.SaveChangesAsync();

        var questionsById = attempt.Exam!.Questions.ToDictionary(q => q.Id);

        return Ok(new
        {
            attempt.Id,
            attempt.ExamId,
            ExamName = attempt.Exam.Name,
            ExamEndTime = attempt.Exam.EndTime,
            StudentId = attempt.StudentId,
            StudentName = attempt.Student?.Name ?? "",
            attempt.StartedAt,
            attempt.FinishedAt,
            attempt.TotalScore,
            attempt.MaxScore,
            attempt.Status,
            Answers = attempt.Answers
                .Select(a => (Answer: a, Question: questionsById.GetValueOrDefault(a.QuestionId)))
                .OrderBy(x => x.Question?.Order ?? int.MaxValue)
                .Select(x => new
                {
                    x.Answer.Id,
                    x.Answer.QuestionId,
                    QuestionText = x.Question?.Text ?? "",
                    QuestionType = x.Question?.QuestionType ?? "",
                    MaxPoints = x.Question?.MaxPoints ?? 0,
                    x.Answer.ResponseText,
                    x.Answer.PointsAwarded,
                    x.Answer.GraderNotes
                })
                .ToList()
        });
    }

    // ---------------------------------------------------------
    // SUBMIT ANSWER (mentés / felülírás, amíg a vizsga tart)
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Student)]
    [HttpPost("submit-answer")]
    public async Task<IActionResult> SubmitAnswer(SubmitAnswerDto dto)
    {
        var attempt = await LoadAttemptWithDetailsAsync(dto.ExamAttemptId);
        if (attempt == null)
            return NotFound("Vizsga kitöltés nem található.");

        if (attempt.StudentId != ActorId)
            return Forbidden("Ez nem a te vizsgád.");

        if (FinalizeIfExpired(attempt))
        {
            await _db.SaveChangesAsync();
            return ConflictMessage("A vizsga ideje lejárt, a vizsga automatikusan be lett adva.");
        }

        if (attempt.Status != AttemptStatus.InProgress)
            return ConflictMessage("A vizsga már be lett adva, a válasz nem módosítható.");

        if (!attempt.Exam!.IsActive)
            return BadRequest("A vizsga jelenleg nem aktív.");

        var question = attempt.Exam.Questions.FirstOrDefault(q => q.Id == dto.QuestionId);
        if (question == null)
            return BadRequest("A kérdés nem ehhez a vizsgához tartozik.");

        var response = dto.ResponseText?.Trim() ?? "";
        if (question.QuestionType == QuestionTypes.MultipleChoice && response.Length > 0 &&
            !GradingService.ParseOptions(question.Options).Contains(response))
            return BadRequest("A válasz nem szerepel a lehetőségek között.");

        var now = DateTime.UtcNow;
        var answer = attempt.Answers.FirstOrDefault(a => a.QuestionId == question.Id);
        if (answer == null)
        {
            attempt.Answers.Add(new Answer { QuestionId = question.Id, ResponseText = response, SubmittedAt = now });
        }
        else
        {
            answer.ResponseText = response;
            answer.SubmittedAt = now;
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException) when (answer == null)
        {
            // Párhuzamos mentés (pl. gépelés utáni automatikus mentés + mező elhagyása) ugyanarra az új válaszra:
            // a másik kérés már beszúrta, ezért azt frissítjük.
            _db.ChangeTracker.Clear();
            var existing = await _db.Answers.FirstAsync(a => a.ExamAttemptId == attempt.Id && a.QuestionId == question.Id);
            existing.ResponseText = response;
            existing.SubmittedAt = now;
            await _db.SaveChangesAsync();
        }

        return Ok(new { Message = "Válasz mentve.", QuestionId = question.Id });
    }

    // ---------------------------------------------------------
    // SUBMIT EXAM ATTEMPT (beadás + automatikus pontozás)
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Student)]
    [HttpPost("submit")]
    public async Task<IActionResult> SubmitExamAttempt(SubmitExamAttemptDto dto)
    {
        var attempt = await LoadAttemptWithDetailsAsync(dto.ExamAttemptId);
        if (attempt == null)
            return NotFound("Vizsga kitöltés nem található.");

        if (attempt.StudentId != ActorId)
            return Forbidden("Ez nem a te vizsgád.");

        if (attempt.Status != AttemptStatus.InProgress)
            return ConflictMessage("A vizsga már be lett adva.");

        // Lejárt vizsgánál a befejezés időpontja a vizsga vége, nem a beadás pillanata
        var now = DateTime.UtcNow;
        GradingService.FinalizeAttempt(attempt, attempt.Exam!.Questions, now > attempt.Exam.EndTime ? attempt.Exam.EndTime : now);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            Message = "Vizsga beadva.",
            attempt.Id,
            attempt.Status,
            attempt.FinishedAt,
            attempt.TotalScore,
            attempt.MaxScore
        });
    }

    // ---------------------------------------------------------
    // LIST MY ATTEMPTS (diák)
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Student)]
    [HttpGet("my-attempts")]
    public async Task<IActionResult> GetMyExamAttempts(int? examId = null, string? status = null, int page = 1, int pageSize = 20)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);

        var studentId = ActorId;
        await FinalizeExpiredAttemptsAsync(_db.ExamAttempts.Where(a => a.StudentId == studentId));

        var query = _db.ExamAttempts.AsNoTracking().Where(a => a.StudentId == studentId);
        if (examId.HasValue)
            query = query.Where(a => a.ExamId == examId.Value);
        if (!string.IsNullOrWhiteSpace(status))
        {
            var s = status.Trim().ToLowerInvariant();
            query = query.Where(a => a.Status == s);
        }

        var totalCount = await query.CountAsync();
        var attempts = await query
            .OrderByDescending(a => a.StartedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.ExamId,
                ExamName = a.Exam!.Name,
                ExamEndTime = a.Exam.EndTime,
                a.StartedAt,
                a.FinishedAt,
                a.TotalScore,
                a.MaxScore,
                a.Status
            })
            .ToListAsync();

        return Ok(new { TotalCount = totalCount, Page = page, PageSize = pageSize, Items = attempts });
    }

    // ---------------------------------------------------------
    // LIST ATTEMPTS FOR AN EXAM (tanár/admin)
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpGet("exam/{examId:int}/attempts")]
    public async Task<IActionResult> GetExamAttempts(int examId, string? status = null, int? studentId = null, int page = 1, int pageSize = 20)
    {
        (page, pageSize) = NormalizePaging(page, pageSize);

        var exam = await _db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId);
        if (exam == null)
            return NotFound("Vizsga nem található.");

        if (!await _access.CanManageExamAsync(ActorRole, ActorId, exam))
            return Forbidden("Nincs jogosultság ehhez a vizsgához.");

        await FinalizeExpiredAttemptsAsync(_db.ExamAttempts.Where(a => a.ExamId == examId));

        var query = _db.ExamAttempts.AsNoTracking().Where(a => a.ExamId == examId);
        if (!string.IsNullOrWhiteSpace(status))
        {
            var s = status.Trim().ToLowerInvariant();
            query = query.Where(a => a.Status == s);
        }
        if (studentId.HasValue)
            query = query.Where(a => a.StudentId == studentId.Value);

        var totalCount = await query.CountAsync();
        var attempts = await query
            .OrderByDescending(a => a.StartedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.ExamId,
                a.StudentId,
                StudentName = a.Student!.Name,
                a.StartedAt,
                a.FinishedAt,
                a.TotalScore,
                a.MaxScore,
                a.Status,
                UngradedCount = a.Answers.Count(ans => ans.PointsAwarded == null)
            })
            .ToListAsync();

        return Ok(new { TotalCount = totalCount, Page = page, PageSize = pageSize, Items = attempts });
    }

    // ---------------------------------------------------------
    // GRADE ANSWER (tanár/admin) – újrapontozás is lehetséges
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpPost("grade-answer")]
    public async Task<IActionResult> GradeAnswer(GradeAnswerDto dto)
    {
        var answer = await _db.Answers
            .Include(a => a.Question)
            .Include(a => a.ExamAttempt!).ThenInclude(at => at.Exam)
            .Include(a => a.ExamAttempt!).ThenInclude(at => at.Answers)
            .FirstOrDefaultAsync(a => a.Id == dto.AnswerId);

        if (answer == null)
            return NotFound("Válasz nem található.");

        var attempt = answer.ExamAttempt!;
        if (!await _access.CanManageExamAsync(ActorRole, ActorId, attempt.Exam!))
            return Forbidden("Nincs jogosultság ennek a vizsgának a javításához.");

        if (attempt.Status == AttemptStatus.InProgress)
            return ConflictMessage("A vizsga még folyamatban van, csak beadás után javítható.");

        if (dto.Points > answer.Question!.MaxPoints)
            return BadRequest($"A pontszám nem lehet nagyobb, mint a maximum ({answer.Question.MaxPoints}).");

        answer.PointsAwarded = dto.Points;
        answer.GraderNotes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
        GradingService.RecalculateStatus(attempt);

        await _db.SaveChangesAsync();

        return Ok(new
        {
            Message = "Válasz értékelve.",
            AnswerId = answer.Id,
            Points = dto.Points,
            AttemptStatus = attempt.Status,
            attempt.TotalScore,
            attempt.MaxScore
        });
    }

    // ---------------------------------------------------------
    // Segédfüggvények
    // ---------------------------------------------------------
    private Task<ExamAttempt?> LoadAttemptWithDetailsAsync(int id) =>
        _db.ExamAttempts
            .Include(a => a.Exam!).ThenInclude(e => e.Questions)
            .Include(a => a.Student)
            .Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.Id == id);

    /// <summary>A vizsga lejárta után a folyamatban lévő kitöltést automatikusan beadjuk.</summary>
    private static bool FinalizeIfExpired(ExamAttempt attempt)
    {
        if (attempt.Status != AttemptStatus.InProgress || DateTime.UtcNow <= attempt.Exam!.EndTime)
            return false;

        GradingService.FinalizeAttempt(attempt, attempt.Exam.Questions, attempt.Exam.EndTime);
        return true;
    }

    private async Task FinalizeExpiredAttemptsAsync(IQueryable<ExamAttempt> scope)
    {
        var now = DateTime.UtcNow;
        var expired = await scope
            .Where(a => a.Status == AttemptStatus.InProgress && a.Exam!.EndTime < now)
            .Include(a => a.Exam!).ThenInclude(e => e.Questions)
            .Include(a => a.Answers)
            .ToListAsync();

        if (expired.Count == 0)
            return;

        foreach (var attempt in expired)
            GradingService.FinalizeAttempt(attempt, attempt.Exam!.Questions, attempt.Exam.EndTime);

        await _db.SaveChangesAsync();
    }

    private static object ToSummary(ExamAttempt attempt, bool resumed) => new
    {
        attempt.Id,
        attempt.ExamId,
        attempt.StudentId,
        attempt.StartedAt,
        attempt.Status,
        attempt.MaxScore,
        Resumed = resumed
    };
}
