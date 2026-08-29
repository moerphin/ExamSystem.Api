using ExamSystem.Api.Services;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrganizationUnitController : ControllerBase
{
    private readonly AppDbContext _db;

    public OrganizationUnitController(AppDbContext db)
    {
        _db = db;
    }

    private string ActorRole => User.FindFirst(System.Security.Claims.ClaimTypes.Role)!.Value;

    [Authorize]
    [HttpPost("create")]
    public IActionResult CreateOu(OrganizationUnitCreateDto dto)
    {
        if (!PermissionService.CanCreateOu(ActorRole))
            return Unauthorized("Nincs jogosultság OU létrehozásához.");

        var ou = new OrganizationUnit
        {
            Name = dto.Name,
            IsActive = true
        };

        _db.OrganizationUnits.Add(ou);
        _db.SaveChanges();

        return Ok("OU létrehozva.");
    }

    [Authorize]
    [HttpPost("update")]
    public IActionResult UpdateOu(OrganizationUnitUpdateDto dto)
    {
        if (!PermissionService.CanModifyOu(ActorRole))
            return Unauthorized("Nincs jogosultság OU módosításához.");

        var ou = _db.OrganizationUnits.FirstOrDefault(o => o.Id == dto.Id);
        if (ou == null)
            return NotFound("OU nem található.");

        ou.Name = dto.Name;
        _db.SaveChanges();

        return Ok("OU módosítva.");
    }

    [Authorize]
    [HttpPost("change-active")]
    public IActionResult ChangeOuActive(OrganizationUnitActiveChangeDto dto)
    {
        if (!PermissionService.CanChangeOuActive(ActorRole))
            return Unauthorized("Nincs jogosultság OU aktív állapotának módosításához.");

        var ou = _db.OrganizationUnits.FirstOrDefault(o => o.Id == dto.Id);
        if (ou == null)
            return NotFound("OU nem található.");

        ou.IsActive = dto.IsActive;
        _db.SaveChanges();

        return Ok("OU aktív állapota módosítva.");
    }

    [Authorize]
    [HttpGet("list")]
    public IActionResult ListOu()
    {
        if (!PermissionService.CanListOu(ActorRole))
            return Unauthorized("Nincs jogosultság OU listázásához.");

        var list = _db.OrganizationUnits
            .Select(o => new
            {
                o.Id,
                o.Name,
                o.IsActive
            })
            .ToList();

        return Ok(list);
    }
}
