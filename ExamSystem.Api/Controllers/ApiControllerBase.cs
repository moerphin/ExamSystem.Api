using System.Security.Claims;
using ExamSystem.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace ExamSystem.Api.Controllers;

/// <summary>Közös alap: a bejelentkezett felhasználó adatai és egységes hibaválaszok.</summary>
[ApiController]
[Route("api/[controller]")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>A bejelentkezett felhasználó szerepköre (kisbetűs).</summary>
    protected string ActorRole => Roles.Normalize(User.FindFirst(ClaimTypes.Role)?.Value);

    /// <summary>A bejelentkezett felhasználó azonosítója. Hiányzó claim esetén 401 (a middleware kezeli).</summary>
    protected int ActorId
    {
        get
        {
            var claim = User.FindFirst("UserId")?.Value;
            if (!int.TryParse(claim, out var userId))
                throw new UnauthorizedAccessException("A felhasználó azonosítója hiányzik vagy érvénytelen.");
            return userId;
        }
    }

    /// <summary>403 – be van jelentkezve, de nincs joga. (A 401 a frontenden kijelentkeztet, ezért ezt kell használni.)</summary>
    protected ObjectResult Forbidden(string message) => StatusCode(StatusCodes.Status403Forbidden, message);

    /// <summary>409 – ütközés az aktuális állapottal (pl. már létezik, már beadva).</summary>
    protected ObjectResult ConflictMessage(string message) => StatusCode(StatusCodes.Status409Conflict, message);

    protected static (int Page, int PageSize) NormalizePaging(int page, int pageSize, int defaultSize = 20, int maxSize = 100)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = defaultSize;
        if (pageSize > maxSize) pageSize = maxSize;
        return (page, pageSize);
    }
}
