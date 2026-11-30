using ExamSystem.Api.Data;
using ExamSystem.Api.Dtos;
using ExamSystem.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ExamSystem.Api.Controllers;

public class OrganizationUnitController : ApiControllerBase
{
    private readonly AppDbContext _db;

    public OrganizationUnitController(AppDbContext db)
    {
        _db = db;
    }

    [Authorize(Roles = Roles.Admins)]
    [HttpPost("create")]
    public async Task<IActionResult> CreateOu(NamedItemCreateDto dto)
    {
        var name = dto.Name.Trim();
        if (await _db.OrganizationUnits.AnyAsync(o => o.Name == name))
            return ConflictMessage("Már létezik ilyen nevű {organizationUnit}.");

        var ou = new OrganizationUnit { Name = name, IsActive = true };
        _db.OrganizationUnits.Add(ou);
        await _db.SaveChangesAsync();

        return Ok(new { ou.Id, ou.Name, ou.IsActive });
    }

    [Authorize(Roles = Roles.Admins)]
    [HttpPost("update")]
    public async Task<IActionResult> UpdateOu(NamedItemUpdateDto dto)
    {
        var ou = await _db.OrganizationUnits.FindAsync(dto.Id);
        if (ou == null)
            return NotFound("{OrganizationUnit} nem található.");

        var name = dto.Name.Trim();
        if (await _db.OrganizationUnits.AnyAsync(o => o.Name == name && o.Id != dto.Id))
            return ConflictMessage("Már létezik ilyen nevű {organizationUnit}.");

        ou.Name = name;
        await _db.SaveChangesAsync();

        return Ok(new { ou.Id, ou.Name, ou.IsActive });
    }

    [Authorize(Roles = Roles.Admins)]
    [HttpPost("change-active")]
    public async Task<IActionResult> ChangeOuActive(ChangeActiveDto dto)
    {
        var ou = await _db.OrganizationUnits.FindAsync(dto.Id);
        if (ou == null)
            return NotFound("{OrganizationUnit} nem található.");

        ou.IsActive = dto.IsActive;
        await _db.SaveChangesAsync();

        return Ok(new { ou.Id, ou.Name, ou.IsActive });
    }

    [Authorize]
    [HttpGet("list")]
    public async Task<IActionResult> ListOu()
    {
        var list = await _db.OrganizationUnits
            .OrderBy(o => o.Name)
            .Select(o => new { o.Id, o.Name, o.IsActive })
            .ToListAsync();

        return Ok(list);
    }
}
