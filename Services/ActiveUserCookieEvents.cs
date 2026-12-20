using System.Security.Claims;
using LetterVault.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using LetterVault.Services;

namespace LetterVault.Services;

// Prevent stale authentication cookies from retaining access after an account, role,
// permission set or Superadmin privilege changes.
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
            .Select(x => new { x.Role, x.IsSuperAdmin, x.PasswordHash })
            .SingleOrDefaultAsync();
        if (current is null)
        {
            await RejectAsync(context);
            return;
        }

        var currentRole = await db.Roles.AsNoTracking()
            .Where(x => x.Name == current.Role && x.IsActive)
            .Select(x => new { x.PermissionProfile, x.PermissionsJson })
            .SingleOrDefaultAsync();
        var currentRoleProfile = currentRole?.PermissionProfile;
        var currentPermissions = PermissionCatalog.Parse(currentRole?.PermissionsJson);
        var cookiePermissions = principal.FindAll(PermissionCatalog.ClaimType).Select(x => x.Value)
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var expectedPermissions = currentPermissions.OrderBy(x => x, StringComparer.Ordinal).ToArray();

        var cookieRoleName = principal.FindFirst("LetterVault.RoleName")?.Value;
        var cookieRoleProfile = principal.FindFirst(ClaimTypes.Role)?.Value;
        var cookieIsSuperAdmin = principal.HasClaim("LetterVault.IsSuperAdmin", "true");
        var cookiePasswordVersion = principal.FindFirst("LetterVault.PasswordVersion")?.Value;
        var currentPasswordVersion = PasswordVersion.ForHash(current.PasswordHash);
        if (currentRoleProfile is null ||
            !string.Equals(cookieRoleName, current.Role, StringComparison.Ordinal) ||
            !string.Equals(cookieRoleProfile, currentRoleProfile, StringComparison.Ordinal) ||
            cookieIsSuperAdmin != current.IsSuperAdmin ||
            !string.Equals(cookiePasswordVersion, currentPasswordVersion, StringComparison.Ordinal) ||
            !cookiePermissions.SequenceEqual(expectedPermissions, StringComparer.Ordinal))
            await RejectAsync(context);
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}