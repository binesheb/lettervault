using System.Security.Claims;
using LetterVault.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using LetterVault.Services;

namespace LetterVault.Controllers;

public class AccountController(AppDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        if (!await db.SetupStates.AnyAsync(x => x.Id == 1 && x.IsComplete))
            return RedirectToAction("Index", "Setup");
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string? username, string? password, string? returnUrl = null)
    {
        if (!await db.SetupStates.AnyAsync(x => x.Id == 1 && x.IsComplete))
            return RedirectToAction("Index", "Setup");
        username = username?.Trim();
        var user = string.IsNullOrWhiteSpace(username)
            ? null
            : await db.Users.SingleOrDefaultAsync(x => x.Username == username && x.IsActive);

        if (user is null || string.IsNullOrEmpty(password) ||
            !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
        {
            ModelState.AddModelError("", "Invalid username or password.");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        var roleRecord = await db.Roles.AsNoTracking().SingleOrDefaultAsync(x => x.Name == user.Role && x.IsActive);
        if (roleRecord is null)
        {
            ModelState.AddModelError("", "Your assigned role is inactive. Contact an administrator.");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, roleRecord.PermissionProfile),
            new("LetterVault.RoleName", user.Role),
            new("LetterVault.PasswordVersion", PasswordVersion.ForHash(user.PasswordHash))
        };
        foreach (var permission in PermissionCatalog.Parse(roleRecord.PermissionsJson))
            claims.Add(new Claim(PermissionCatalog.ClaimType, permission));
        if (user.IsSuperAdmin)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Superadmin"));
            claims.Add(new Claim("LetterVault.IsSuperAdmin", "true"));
        }
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));

        var defaultPath = claims.Any(x => x.Type == PermissionCatalog.ClaimType && x.Value == "dashboard.view") ? "/"
            : claims.Any(x => x.Type == PermissionCatalog.ClaimType && x.Value == "letters.view") ? "/Letters"
            : claims.Any(x => x.Type == PermissionCatalog.ClaimType && x.Value == "users.manage") ? "/Admin/Users"
            : claims.Any(x => x.Type == PermissionCatalog.ClaimType && x.Value == "organization.manage") ? "/Admin/Organization"
            : claims.Any(x => x.Type == PermissionCatalog.ClaimType && x.Value == "settings.manage") ? "/Admin/Letterhead"
            : claims.Any(x => x.Type == PermissionCatalog.ClaimType && x.Value == "audit.view") ? "/Admin/Audit"
            : "/Account/Denied";
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : defaultPath);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult Denied() => Content("Access denied.");
}
