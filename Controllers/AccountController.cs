using System.Security.Claims;
using LetterVault.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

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

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, await db.Roles.Where(x => x.Name == user.Role && x.IsActive)
                .Select(x => x.PermissionProfile).FirstOrDefaultAsync() ?? "ReadOnly"),
            new Claim("LetterVault.RoleName", user.Role)
        }.ToList();
        if (user.IsSuperAdmin)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Superadmin"));
            claims.Add(new Claim("LetterVault.IsSuperAdmin", "true"));
        }
        if (!await db.Roles.AnyAsync(x => x.Name == user.Role && x.IsActive))
        {
            ModelState.AddModelError("", "Your assigned role is inactive. Contact an administrator.");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));

        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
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
