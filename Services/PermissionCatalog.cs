using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace LetterVault.Services;

public static class PermissionCatalog
{
    public const string ClaimType = "LetterVault.Permission";
    public const string SuperadminPolicy = "superadmin";

    public static readonly string[] All =
    [
        "dashboard.view",
        "letters.view", "letters.create", "letters.edit", "letters.pdf", "letters.archive", "letters.approve",
        "users.manage", "organization.manage", "settings.manage", "audit.view"
    ];

    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>
    {
        ["dashboard.view"] = "Dashboard — view",
        ["letters.view"] = "Correspondence — list, search and view",
        ["letters.create"] = "Correspondence — create",
        ["letters.edit"] = "Correspondence — edit",
        ["letters.pdf"] = "Correspondence — download PDF",
        ["letters.archive"] = "Correspondence — archive and restore",
        ["letters.approve"] = "Correspondence — approve or reject assigned letters",
        ["users.manage"] = "User accounts — create, update and disable",
        ["organization.manage"] = "Organization — departments and showrooms",
        ["settings.manage"] = "Company branding and letterhead settings",
        ["audit.view"] = "Audit log — view"
    };

    public static bool RequiresOrganizationScope(string? permissionProfile, IReadOnlyCollection<string>? permissions = null) =>
        permissionProfile is "User" or "ReadOnly" ||
        (permissionProfile == "Custom" && permissions?.Any(permission =>
            permission.StartsWith("letters.", StringComparison.Ordinal)) == true);

    public static string[] Defaults(string profile) => profile switch
    {
        "Administrator" => All.ToArray(),
        "User" => ["dashboard.view", "letters.view", "letters.create", "letters.edit", "letters.pdf", "letters.approve"],
        "ReadOnly" => ["dashboard.view", "letters.view", "letters.pdf"],
        _ => []
    };

    public static string[] Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return (JsonSerializer.Deserialize<string[]>(json) ?? [])
                .Where(x => All.Contains(x, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal).ToArray();
        }
        catch (JsonException) { return []; }
    }

    public static string Serialize(IEnumerable<string>? permissions)
    {
        var valid = (permissions ?? [])
            .Where(x => All.Contains(x, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal).ToArray();
        return JsonSerializer.Serialize(valid);
    }

    public static bool IsValid(IEnumerable<string>? permissions)
    {
        if (permissions is null) return false;
        var selected = permissions.Distinct(StringComparer.Ordinal).ToArray();
        if (selected.Length == 0 || selected.Any(x => !All.Contains(x, StringComparer.Ordinal))) return false;
        // Correspondence actions always require view/search. Anyone allowed to create
        // letters must also be able to self-approve when no manager is assigned.
        if (selected.Any(x => x is "letters.create" or "letters.edit" or "letters.pdf" or "letters.archive" or "letters.approve")
            && !selected.Contains("letters.view", StringComparer.Ordinal)) return false;
        return !selected.Contains("letters.create", StringComparer.Ordinal)
            || selected.Contains("letters.approve", StringComparer.Ordinal);
    }

    public static void Register(AuthorizationOptions options)
    {
        foreach (var permission in All)
        {
            var key = permission;
            options.AddPolicy(key, policy => policy.RequireAssertion(context =>
                context.User.IsInRole("Superadmin") ||
                context.User.HasClaim(ClaimType, key)));
        }
        options.AddPolicy(SuperadminPolicy, policy =>
            policy.RequireAssertion(context => context.User.IsInRole("Superadmin")));
        options.AddPolicy("letterhead.artwork.view", policy =>
            policy.RequireAssertion(context =>
                context.User.IsInRole("Superadmin") ||
                context.User.HasClaim(ClaimType, "settings.manage") ||
                context.User.HasClaim(ClaimType, "letters.view")));
    }
}
