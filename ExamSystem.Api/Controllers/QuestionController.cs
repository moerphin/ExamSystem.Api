using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using ExamSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

public class QuestionController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly AccessService _access;

    public QuestionController(AppDbContext db, AccessService access)
    {
        _db = db;
        _access = access;
    }

    // ---------------------------------------------------------
    // CREATE QUESTION
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpPost("create")]
    public async Task<IActionResult> CreateQuestion(CreateQuestionDto dto)
    {
        var exam = await _db.Exams.FindAsync(dto.ExamId);
        if (exam == null)
            return NotFound("Vizsga nem található.");

        var error = await CheckExamEditableAsync(exam);
        if (error != null) return error;

        var (normalized, validationError) = NormalizeQuestionData(dto);
        if (validationError != null) return BadRequest(validationError);

        var question = new Question
        {
            ExamId = exam.Id,
            Text = normalized.Text,
            QuestionType = normalized.QuestionType,
            Options = normalized.Options,
            CorrectAnswer = normalized.CorrectAnswer,
            MaxPoints = normalized.MaxPoints,
            Order = normalized.Order,
            CreatedAt = DateTime.UtcNow
        };

        _db.Questions.Add(question);
        await _db.SaveChangesAsync();

        return Ok(ToStaffView(question));
    }

    // ---------------------------------------------------------
    // GET QUESTION BY ID
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Everyone)]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetQuestion(int id)
    {
        var question = await _db.Questions.AsNoTracking().Include(q => q.Exam).FirstOrDefaultAsync(q => q.Id == id);
        if (question == null)
            return NotFound("Kérdés nem található.");

        var (canView, isStaff) = await CanViewQuestionsAsync(question.Exam!);
        if (!canView)
            return Forbidden("Nincs jogosultság ehhez a kérdéshez.");

        return Ok(isStaff ? ToStaffView(question) : ToStudentView(question));
    }

    // ---------------------------------------------------------
    // LIST QUESTIONS BY EXAM
    // Diák csak azután látja a kérdéseket, hogy elkezdte a vizsgát, és sosem látja a helyes választ.
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Everyone)]
    [HttpGet("exam/{examId:int}")]
    public async Task<IActionResult> ListQuestionsByExam(int examId, int page = 1, int pageSize = 100)
    {
        (page, pageSize) = NormalizePaging(page, pageSize, defaultSize: 100, maxSize: 500);

        var exam = await _db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId);
        if (exam == null)
            return NotFound("Vizsga nem található.");

        var (canView, isStaff) = await CanViewQuestionsAsync(exam);
        if (!canView)
            return Forbidden("A kérdések csak a vizsga megkezdése után láthatók.");

        var query = _db.Questions.AsNoTracking().Where(q => q.ExamId == examId);
        var totalCount = await query.CountAsync();
        var questions = await query
            .OrderBy(q => q.Order).ThenBy(q => q.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new
        {
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            Items = isStaff ? questions.Select(ToStaffView).ToList() : questions.Select(ToStudentView).ToList()
        });
    }

    // ---------------------------------------------------------
    // UPDATE QUESTION
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpPut("update")]
    public async Task<IActionResult> UpdateQuestion(UpdateQuestionDto dto)
    {
        var question = await _db.Questions.Include(q => q.Exam).FirstOrDefaultAsync(q => q.Id == dto.Id);
        if (question == null)
            return NotFound("Kérdés nem található.");

        var error = await CheckExamEditableAsync(question.Exam!);
        if (error != null) return error;

        var (normalized, validationError) = NormalizeQuestionData(dto);
        if (validationError != null) return BadRequest(validationError);

        question.Text = normalized.Text;
        question.QuestionType = normalized.QuestionType;
        question.Options = normalized.Options;
        question.CorrectAnswer = normalized.CorrectAnswer;
        question.MaxPoints = normalized.MaxPoints;
        question.Order = normalized.Order;

        await _db.SaveChangesAsync();
        return Ok(ToStaffView(question));
    }

    // ---------------------------------------------------------
    // DELETE QUESTION
    // ---------------------------------------------------------
    [Authorize(Roles = Roles.Staff)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteQuestion(int id)
    {
        var question = await _db.Questions.Include(q => q.Exam).FirstOrDefaultAsync(q => q.Id == id);
        if (question == null)
            return NotFound("Kérdés nem található.");

        var error = await CheckExamEditableAsync(question.Exam!);
        if (error != null) return error;

        _db.Questions.Remove(question);
        await _db.SaveChangesAsync();

        return Ok(new { Message = "Kérdés törölve.", Id = id });
    }

    // ---------------------------------------------------------
    // Segédfüggvények
    // ---------------------------------------------------------

    /// <summary>
    /// A kérdéssort csak a vizsga kezelője módosíthatja, és csak amíg senki nem kezdte el
    /// (különben a már beadott válaszok pontszáma / a maximum pontszám érvénytelenné válna).
    /// </summary>
    private async Task<IActionResult?> CheckExamEditableAsync(Exam exam)
    {
        if (!await _access.CanManageExamAsync(ActorRole, ActorId, exam))
            return Forbidden("Nincs jogosultság ennek a vizsgának a kérdéseit kezelni.");

        if (await _db.ExamAttempts.AnyAsync(a => a.ExamId == exam.Id))
            return ConflictMessage("A vizsgát már elkezdték, a kérdések nem módosíthatók.");

        return null;
    }

    private async Task<(bool CanView, bool IsStaff)> CanViewQuestionsAsync(Exam exam)
    {
        if (ActorRole == Roles.Student)
        {
            var hasAttempt = await _db.ExamAttempts.AnyAsync(a => a.ExamId == exam.Id && a.StudentId == ActorId);
            return (hasAttempt, false);
        }

        return (await _access.CanManageExamAsync(ActorRole, ActorId, exam), true);
    }

    private static (QuestionDataDto Data, string? Error) NormalizeQuestionData(QuestionDataDto dto)
    {
        var type = QuestionTypes.Normalize(dto.QuestionType);
        if (!QuestionTypes.IsValid(type))
            return (dto, "Ismeretlen kérdéstípus. Lehetséges: " + string.Join(", ", QuestionTypes.All) + ".");

        var text = dto.Text.Trim();
        if (text.Length == 0)
            return (dto, "A kérdés szövege kötelező.");

        string? options = null;
        var correct = string.IsNullOrWhiteSpace(dto.CorrectAnswer) ? null : dto.CorrectAnswer.Trim();

        if (type == QuestionTypes.MultipleChoice)
        {
            var optionList = GradingService.ParseOptions(dto.Options);
            if (optionList.Count < 2)
                return (dto, "Feleletválasztós kérdéshez legalább két lehetőség kell (vesszővel elválasztva).");
            if (optionList.Distinct(StringComparer.OrdinalIgnoreCase).Count() != optionList.Count)
                return (dto, "A lehetőségek nem ismétlődhetnek.");

            if (correct != null)
            {
                var match = optionList.FirstOrDefault(o =>
                    GradingService.NormalizeAnswer(o) == GradingService.NormalizeAnswer(correct));
                if (match == null)
                    return (dto, "A helyes válasznak a lehetőségek egyikének kell lennie.");
                correct = match;
            }

            options = string.Join(",", optionList);
        }
        else if (type == QuestionTypes.Essay)
        {
            correct = null; // esszét mindig kézzel pontozunk
        }

        return (new QuestionDataDto
        {
            Text = text,
            QuestionType = type,
            Options = options,
            CorrectAnswer = correct,
            MaxPoints = dto.MaxPoints,
            Order = dto.Order
        }, null);
    }

    private static object ToStaffView(Question q) => new
    {
        q.Id,
        q.ExamId,
        q.Text,
        q.QuestionType,
        q.Options,
        q.CorrectAnswer,
        q.MaxPoints,
        q.Order,
        q.CreatedAt
    };

    private static object ToStudentView(Question q) => new
    {
        q.Id,
        q.ExamId,
        q.Text,
        q.QuestionType,
        q.Options,
        q.MaxPoints,
        q.Order
    };
}
