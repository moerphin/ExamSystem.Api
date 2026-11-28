using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using ExamSystem.Api.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

public class AuthController : ApiControllerBase
{
    // Időzítés-alapú felhasználó-felderítés ellen: nem létező e-mailnél is lefut egy BCrypt ellenőrzés
    private static readonly string DummyHash = PasswordHelper.HashPassword(Guid.NewGuid().ToString());

    private readonly AppDbContext _db;

    public AuthController(AppDbContext db)
    {
        _db = db;
    }

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("register-student")]
    public async Task<IActionResult> RegisterStudent(StudentRegisterDto dto)
    {
        var email = EmailHelper.Normalize(dto.Email);

        if (await _db.Users.AnyAsync(u => u.Email == email))
            return ConflictMessage("Ezzel az email címmel már regisztráltak.");

        var student = new User
        {
            Name = dto.Name.Trim(),
            Email = email,
            Role = Roles.Student,
            IsActive = false, // admin/tanár aktiválja
            PasswordHash = PasswordHelper.HashPassword(dto.Password)
        };

        _db.Users.Add(student);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Dupla kattintás: a párhuzamos kérés már létrehozta (egyedi e-mail index)
            return ConflictMessage("Ezzel az email címmel már regisztráltak.");
        }

        return Ok(new
        {
            Message = "A regisztráció sikeres. A fiók aktiválásra vár.",
            StudentId = student.Id
        });
    }

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto, [FromServices] JwtService jwt)
    {
        var email = EmailHelper.Normalize(dto.Email);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        var passwordOk = PasswordHelper.VerifyPassword(dto.Password, user?.PasswordHash ?? DummyHash);
        if (user == null || !passwordOk)
            return Unauthorized("Hibás email vagy jelszó.");

        if (!user.IsActive)
            return Forbidden("A fiók még nincs aktiválva.");

        var token = jwt.GenerateToken(user.Id, user.Role);

        return Ok(new
        {
            Token = token,
            Role = user.Role,
            UserId = user.Id,
            user.Name
        });
    }
}
