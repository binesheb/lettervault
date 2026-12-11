using LetterVault.Web.Data;
using LetterVault.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Web.Controllers;
[ApiController, Authorize(Roles = LetterRoles.Administrator), Route("api/admin")]
public sealed class AdminController(LetterVaultDbContext db, UserManager<ApplicationUser> users) : ControllerBase
{
    [HttpGet("letterhead")]
    public async Task<IActionResult> GetLetterhead(CancellationToken ct) =>
        Ok(await db.LetterHeads.AsNoTracking().Where(x => x.IsActive).Select(x => new { x.Id, x.Name, x.CompanyName,
            x.Address, x.ContactInformation, x.FooterText, x.LogoPath }).FirstOrDefaultAsync(ct));
    [HttpPut("letterhead/{id:int}")]
    public async Task<IActionResult> UpdateLetterhead(int id, LetterHeadUpdate r, CancellationToken ct)
    {
        var h = await db.LetterHeads.FindAsync([id], ct); if (h is null) return NotFound();
        h.Name = r.Name.Trim(); h.CompanyName = r.CompanyName.Trim(); h.Address = r.Address?.Trim() ?? "";
        h.ContactInformation = r.ContactInformation?.Trim() ?? ""; h.FooterText = r.FooterText?.Trim() ?? ""; h.LogoPath = r.LogoPath;
        await db.SaveChangesAsync(ct); return NoContent();
    }
    [HttpGet("users")]
    public async Task<IActionResult> Users(CancellationToken ct) => Ok(await users.Users.AsNoTracking().OrderBy(x => x.UserName)
        .Select(x => new { x.Id, x.UserName, x.Email, x.FullName, x.LockoutEnd }).ToListAsync(ct));
    [HttpPost("users")]
    public async Task<IActionResult> CreateUser(CreateUserRequest r)
    {
        if (!LetterRoles.All.Contains(r.Role)) return BadRequest(new { message = "Invalid role." });
        var u = new ApplicationUser { UserName = r.Username.Trim(), Email = r.Email.Trim(), FullName = r.FullName.Trim(),
            EmailConfirmed = true, DepartmentId = r.DepartmentId };
        var result = await users.CreateAsync(u, r.Password);
        if (!result.Succeeded) return BadRequest(new { errors = result.Errors.Select(x => x.Description) });
        await users.AddToRoleAsync(u, r.Role); return Created($"/api/admin/users/{u.Id}", new { u.Id, u.UserName });
    }
    [HttpPost("users/{id}/disable")]
    public async Task<IActionResult> DisableUser(string id)
    {
        var u = await users.FindByIdAsync(id); if (u is null) return NotFound();
        u.LockoutEnabled = true; u.LockoutEnd = DateTimeOffset.MaxValue; await users.UpdateAsync(u); return NoContent();
    }
}
public sealed record LetterHeadUpdate(string Name, string CompanyName, string? Address, string? ContactInformation, string? FooterText, string? LogoPath);
public sealed record CreateUserRequest(string Username, string Email, string FullName, string Password, string Role, int? DepartmentId);
