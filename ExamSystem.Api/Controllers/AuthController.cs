using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using ExamSystem.Api.Utils;
using Microsoft.AspNetCore.Mvc;

namespace ExamSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;

    public AuthController(AppDbContext db)
    {
        _db = db;
    }

    [HttpPost("register-student")]
    public IActionResult RegisterStudent(StudentRegisterDto dto)
    {
        // email egyediség
        if (_db.Users.Any(u => u.Email == dto.Email))
            return BadRequest("Ezzel az email címmel már regisztráltak.");

        // létrehozzuk a diákot
        var student = new User
        {
            Name = dto.Name,
            Email = dto.Email,
            Role = "Student",
            IsActive = false, // diák mindig inaktív
            PasswordHash = PasswordHelper.HashPassword(dto.Password),
            PrimaryOrganizationUnitId = null, // majd admin/tanár beállítja
            Subjects = new List<Subject>() // üres
        };

        _db.Users.Add(student);
        _db.SaveChanges();

        return Ok(new
        {
            Message = "A regisztráció sikeres. A fiók aktiválásra vár.",
            StudentId = student.Id
        });
    }
    [HttpPost("login")]
    public IActionResult Login(LoginDto dto, [FromServices] JwtService jwt)
    {
        var user = _db.Users.FirstOrDefault(u => u.Email == dto.Email);
        if (user == null)
            return Unauthorized("Hibás email vagy jelszó.");

        if (!PasswordHelper.VerifyPassword(dto.Password, user.PasswordHash))
            return Unauthorized("Hibás email vagy jelszó.");

        if (!user.IsActive)
            return Unauthorized("A fiók még nincs aktiválva.");

        var token = jwt.GenerateToken(user.Id, user.Role);

        return Ok(new
        {
            Token = token,
            Role = user.Role,
            UserId = user.Id
        });
    }

}
