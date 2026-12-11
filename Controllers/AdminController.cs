using System.Security.Claims;
using Ganss.Xss;
using LetterVault.Data;
using LetterVault.Models;
using LetterVault.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Controllers;

[Authorize(Roles = "Administrator")]
public class AdminController(AppDbContext db, AuditService audit) : Controller
{
    public async Task<IActionResult> Users()
    {
        ViewBag.Users = await db.Users.OrderBy(x => x.Username).ToListAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(string? username, string? password, string? role)
    {
        username = (username ?? "").Trim();
        if (username.Length < 3 || string.IsNullOrWhiteSpace(password) || password.Length < 12 || !new[] { "Administrator", "User", "ReadOnly" }.Contains(role ?? ""))
        {
            TempData["Error"] = "Username must be at least 3 characters, password at least 12 characters, and role must be valid.";
            return RedirectToAction(nameof(Users));
        }
        if (await db.Users.AnyAsync(x => x.Username == username))
        {
            TempData["Error"] = "That username already exists.";
            return RedirectToAction(nameof(Users));
        }
        var user = new AppUser { Username = username, PasswordHash = BCrypt.Net.BCrypt.HashPassword(password), Role = role! };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "User created", user.Id.ToString(), $"{username} ({role})");
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.Id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))
        {
            TempData["Error"] = "You cannot disable your own account.";
            return RedirectToAction(nameof(Users));
        }
        user.IsActive = !user.IsActive;
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), user.IsActive ? "User enabled" : "User disabled", user.Id.ToString(), user.Username);
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(int id, string? newPassword)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 12)
        {
            TempData["Error"] = "Password must contain at least 12 characters.";
            return RedirectToAction(nameof(Users));
        }
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Password reset", user.Id.ToString(), user.Username);
        return RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> Letterhead()
    {
        var model = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive)
            ?? new LetterHead { Name = "Default", HeaderHtml = "", FooterHtml = "" };
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Letterhead(LetterHead input)
    {
        var sanitizer = new HtmlSanitizer();
        var current = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
        if (current is null)
        {
            current = new LetterHead { Name = "Jayalakshmi Silks — Default" };
            db.LetterHeads.Add(current);
        }
        current.HeaderHtml = sanitizer.Sanitize(input.HeaderHtml ?? "");
        current.FooterHtml = sanitizer.Sanitize(input.FooterHtml ?? "");
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Letterhead updated", current.Id.ToString());
        TempData["Success"] = "Letterhead settings saved.";
        return RedirectToAction(nameof(Letterhead));
    }

    public async Task<IActionResult> Audit()
    {
        return View(await db.AuditLogs.OrderByDescending(x => x.PerformedDate).Take(500).ToListAsync());
    }
}