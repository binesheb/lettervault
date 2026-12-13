using System.Security.Claims;
using LetterVault.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Services;

// Prevent stale authentication cookies from retaining access after an account is disabled
// or its role is changed by an Administrator.
public sealed class ActiveUserCookieEvents(AppDbContext db) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal is null ||
            !int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            await RejectAsync(context);
            return;
        }

        var current = await db.Users.AsNoTracking()
            .Where(x => x.Id == userId && x.IsActive)
            .Select(x => new { x.Role, x.IsSuperAdmin })
            .SingleOrDefaultAsync();
        if (current is null)
        {
            await RejectAsync(context);
            return;
        }

        var currentRoleProfile = await db.Roles.AsNoTracking()
            .Where(x => x.Name == current.Role && x.IsActive)
            .Select(x => x.PermissionProfile)
            .SingleOrDefaultAsync();

        var cookieRoleName = principal.FindFirst("LetterVault.RoleName")?.Value;
        var cookieRoleProfile = principal.FindFirst(ClaimTypes.Role)?.Value;
        var cookieIsSuperAdmin = principal.HasClaim("LetterVault.IsSuperAdmin", "true");
        if (currentRoleProfile is null ||
            !string.Equals(cookieRoleName, current.Role, StringComparison.Ordinal) ||
            !string.Equals(cookieRoleProfile, currentRoleProfile, StringComparison.Ordinal) ||
            cookieIsSuperAdmin != current.IsSuperAdmin)
            await RejectAsync(context);
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}