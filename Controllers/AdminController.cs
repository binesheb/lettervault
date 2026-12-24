using System.Security.Claims;
using LetterVault.Data;
using LetterVault.Models;
using LetterVault.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Controllers;

[Authorize]
public class AdminController(AppDbContext db, AuditService audit, IWebHostEnvironment env, IConfiguration config) : Controller
{
    private string BrandingDirectory => config["LETTERVAULT_BRANDING_PATH"] ?? Path.Combine(env.ContentRootPath, "App_Data", "branding");
    private string BrandingPath => Path.Combine(BrandingDirectory, "company-logo");

    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> Users()
    {
        ViewBag.Users = await db.Users.Include(x => x.Department).Include(x => x.Showroom)
            .Include(x => x.ReportingManager)
            .Include(x => x.DepartmentAssignments).ThenInclude(x => x.Department)
            .Include(x => x.ShowroomAssignments).ThenInclude(x => x.Showroom)
            .OrderBy(x => x.Username).ToListAsync();
        var activeUsers = await db.Users.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.DisplayName).ThenBy(x => x.Username).ToListAsync();
        var rolesByName = await db.Roles.AsNoTracking().ToDictionaryAsync(x => x.Name, x => x.PermissionsJson);
        ViewBag.ReportingManagers = activeUsers.Where(x => x.IsSuperAdmin ||
            PermissionCatalog.Parse(rolesByName.GetValueOrDefault(x.Role)).Contains("letters.approve")).ToList();
        ViewBag.Roles = await db.Roles.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Departments = await db.Departments.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Showrooms = await db.Showrooms.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> CreateUser(string? username, string? displayName, string? password, string? role, int[]? departmentIds, int[]? showroomIds, int? reportingManagerId)
    {
        username = (username ?? "").Trim();
        displayName = (displayName ?? "").Trim();
        var selectedDepartments = (departmentIds ?? []).Distinct().ToArray();
        var selectedShowrooms = (showroomIds ?? []).Distinct().ToArray();
        var targetRole = await db.Roles.SingleOrDefaultAsync(x => x.Name == role && x.IsActive);
        var targetRolePermissions = targetRole is null ? Array.Empty<string>() : PermissionCatalog.Parse(targetRole.PermissionsJson);
        if (targetRole is not null && targetRolePermissions.Length == 0)
            targetRolePermissions = PermissionCatalog.Defaults(targetRole.PermissionProfile);
        if (username.Length < 3 || displayName.Length is < 2 or > 150 || string.IsNullOrWhiteSpace(password) || password.Length < 12 ||
            targetRole is null || !CanAssignRole(targetRole) ||
            (PermissionCatalog.RequiresOrganizationScope(targetRole.PermissionProfile, targetRolePermissions) && (selectedDepartments.Length == 0 || selectedShowrooms.Length == 0)) ||
            (selectedDepartments.Length > 0 && await db.Departments.CountAsync(x => selectedDepartments.Contains(x.Id) && x.IsActive) != selectedDepartments.Length) ||
            (selectedShowrooms.Length > 0 && await db.Showrooms.CountAsync(x => selectedShowrooms.Contains(x.Id) && x.IsActive) != selectedShowrooms.Length))
        {
            TempData["Error"] = "Check the display name, username, password, permitted role and selected active departments/showrooms. You cannot assign permissions your account does not hold.";
            return RedirectToAction(nameof(Users));
        }
        if (reportingManagerId.HasValue && !await CanBeReportingManagerAsync(reportingManagerId.Value))
        {
            TempData["Error"] = "Select an active Reporting Manager or leave the field unassigned.";
            return RedirectToAction(nameof(Users));
        }
        if (await db.Users.AnyAsync(x => x.Username == username))
        {
            TempData["Error"] = "That username already exists.";
            return RedirectToAction(nameof(Users));
        }
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        if (reportingManagerId.HasValue && !await CanBeReportingManagerAsync(reportingManagerId.Value))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Select an active user with approval permission as Reporting Manager.";
            return RedirectToAction(nameof(Users));
        }
        var user = new AppUser { Username = username, DisplayName = displayName, PasswordHash = BCrypt.Net.BCrypt.HashPassword(password), Role = role!,
            DepartmentId = selectedDepartments.Length > 0 ? selectedDepartments[0] : (int?)null,
            ShowroomId = selectedShowrooms.Length > 0 ? selectedShowrooms[0] : (int?)null,
            ReportingManagerId = reportingManagerId };
        foreach (var departmentId in selectedDepartments) user.DepartmentAssignments.Add(new UserDepartment { User = user, DepartmentId = departmentId });
        foreach (var showroomId in selectedShowrooms) user.ShowroomAssignments.Add(new UserShowroom { User = user, ShowroomId = showroomId });
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "User created", user.Id.ToString(),
            $"{username} ({role}); manager={reportingManagerId?.ToString() ?? "none"}; departments={string.Join(",", selectedDepartments)}; showrooms={string.Join(",", selectedShowrooms)}", "Users");
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> ToggleActive(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        await AcquireSuperadminGovernanceLockAsync();
        var user = await db.Users.FindAsync(id);
        if (user is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }
        if (user.Id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "You cannot disable your own account.";
            return RedirectToAction(nameof(Users));
        }
        if (user.IsActive && await db.Letters.AnyAsync(x => x.Status == "Pending Approval" && x.ApproverUserId == id))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "This account is the assigned approver for pending letters. Reassign or resolve those approvals before disabling the account.";
            return RedirectToAction(nameof(Users));
        }
        if (user.IsActive && await db.Users.AnyAsync(x => x.IsActive && x.ReportingManagerId == id))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "This account is the active Reporting Manager for other users. Reassign those users before disabling it.";
            return RedirectToAction(nameof(Users));
        }
        if (user.IsSuperAdmin && !User.IsInRole("Superadmin"))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Only a Superadmin can change another Superadmin account.";
            return RedirectToAction(nameof(Users));
        }
        if (user.IsSuperAdmin && user.IsActive &&
            await db.Users.CountAsync(x => x.IsSuperAdmin && x.IsActive) <= 1)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "The last active Superadmin cannot be disabled.";
            return RedirectToAction(nameof(Users));
        }
        user.IsActive = !user.IsActive;
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), user.IsActive ? "User enabled" : "User disabled", user.Id.ToString(), user.Username, "Users");
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "superadmin")]
    public async Task<IActionResult> ToggleSuperAdmin(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        await AcquireSuperadminGovernanceLockAsync();
        var user = await db.Users.FindAsync(id);
        if (user is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }
        if (!user.IsSuperAdmin && !user.IsActive)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Enable the account before promoting it to Superadmin.";
            return RedirectToAction(nameof(Users));
        }
        if (user.IsSuperAdmin && await db.Letters.AnyAsync(x =>
            x.Status == "Pending Approval" && x.ApproverUserId == id))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "This Superadmin has pending approvals. Resolve or reassign them before revoking Superadmin access.";
            return RedirectToAction(nameof(Users));
        }
        if (user.IsSuperAdmin)
        {
            var assignedRole = await db.Roles.AsNoTracking().SingleOrDefaultAsync(x => x.Name == user.Role && x.IsActive);
            var assignedPermissions = PermissionCatalog.Parse(assignedRole?.PermissionsJson);
            if (assignedPermissions.Length == 0 && assignedRole is not null)
                assignedPermissions = PermissionCatalog.Defaults(assignedRole.PermissionProfile);
            if (!assignedPermissions.Contains("letters.approve", StringComparer.Ordinal) &&
                await db.Users.AnyAsync(x => x.IsActive && x.ReportingManagerId == id))
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "This Superadmin is an assigned Reporting Manager. Reassign direct reports or grant approval permission before revoking Superadmin access.";
                return RedirectToAction(nameof(Users));
            }
        }
        if (user.IsSuperAdmin && user.IsActive &&
            await db.Users.CountAsync(x => x.IsSuperAdmin && x.IsActive) <= 1)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "The last active Superadmin cannot be demoted.";
            return RedirectToAction(nameof(Users));
        }
        user.IsSuperAdmin = !user.IsSuperAdmin;
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), user.IsSuperAdmin ? "Superadmin granted" : "Superadmin revoked", user.Id.ToString(), user.Username, "Users");
        await transaction.CommitAsync();
        TempData["Success"] = user.IsSuperAdmin
            ? $"Superadmin access granted to {user.Username}. Their next request will refresh their session."
            : $"Superadmin access revoked from {user.Username}. Their next request will require a fresh sign-in.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> ResetPassword(int id, string? newPassword)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.IsSuperAdmin && !User.IsInRole("Superadmin"))
        {
            TempData["Error"] = "Only a Superadmin can reset another Superadmin password.";
            return RedirectToAction(nameof(Users));
        }
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 12)
        {
            TempData["Error"] = "Password must contain at least 12 characters.";
            return RedirectToAction(nameof(Users));
        }
        await using var transaction = await db.Database.BeginTransactionAsync();
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Password reset", user.Id.ToString(), user.Username, "Users");
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Users));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "users.manage")]
    public async Task<IActionResult> UpdateUserAssignment(int id, string? displayName, string? role, int[]? departmentIds, int[]? showroomIds, int? reportingManagerId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var user = await db.Users.Include(x => x.DepartmentAssignments).Include(x => x.ShowroomAssignments)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (user is null) return NotFound();
        if (user.IsSuperAdmin && !User.IsInRole("Superadmin"))
        {
            TempData["Error"] = "Only a Superadmin can change another Superadmin's role or assignments.";
            return RedirectToAction(nameof(Users));
        }
        displayName = (displayName ?? "").Trim();
        var selectedDepartments = (departmentIds ?? []).Distinct().ToArray();
        var selectedShowrooms = (showroomIds ?? []).Distinct().ToArray();
        var targetRole = await db.Roles.SingleOrDefaultAsync(x => x.Name == role && x.IsActive);
        var targetRolePermissions = targetRole is null ? Array.Empty<string>() : PermissionCatalog.Parse(targetRole.PermissionsJson);
        if (targetRole is not null && targetRolePermissions.Length == 0)
            targetRolePermissions = PermissionCatalog.Defaults(targetRole.PermissionProfile);
        if (displayName.Length is < 2 or > 150 || targetRole is null || !CanAssignRole(targetRole) ||
            (PermissionCatalog.RequiresOrganizationScope(targetRole.PermissionProfile, targetRolePermissions) && (selectedDepartments.Length == 0 || selectedShowrooms.Length == 0)) ||
            (selectedDepartments.Length > 0 && await db.Departments.CountAsync(x => selectedDepartments.Contains(x.Id) && x.IsActive) != selectedDepartments.Length) ||
            (selectedShowrooms.Length > 0 && await db.Showrooms.CountAsync(x => selectedShowrooms.Contains(x.Id) && x.IsActive) != selectedShowrooms.Length))
        {
            TempData["Error"] = "Select a permitted active role and only active departments/showrooms. Only Superadmin can assign administrative permissions you do not hold.";
            return RedirectToAction(nameof(Users));
        }
        var proposedRolePermissions = targetRolePermissions;
        if (!user.IsSuperAdmin && !proposedRolePermissions.Contains("letters.approve", StringComparer.Ordinal) &&
            await db.Letters.AnyAsync(x => x.Status == "Pending Approval" && x.ApproverUserId == id))
        {
            TempData["Error"] = "This user has pending approvals. Keep approval permission or resolve/reassign those letters before changing the role.";
            return RedirectToAction(nameof(Users));
        }
        if (!user.IsSuperAdmin && !proposedRolePermissions.Contains("letters.approve", StringComparer.Ordinal) &&
            await db.Users.AnyAsync(x => x.IsActive && x.ReportingManagerId == id))
        {
            TempData["Error"] = "This user is an active Reporting Manager. Preserve approval permission or reassign their direct reports before changing the role.";
            return RedirectToAction(nameof(Users));
        }
        if (reportingManagerId == id ||
            (reportingManagerId.HasValue && !await CanBeReportingManagerAsync(reportingManagerId.Value)) ||
            await WouldCreateReportingCycleAsync(id, reportingManagerId))
        {
            TempData["Error"] = "Reporting Manager must be a different active user and cannot create a circular reporting relationship.";
            return RedirectToAction(nameof(Users));
        }
        var previousManagerId = user.ReportingManagerId;
        user.ReportingManagerId = reportingManagerId;
        user.DisplayName = displayName;
        user.Role = role!;
        var removedDepartments = user.DepartmentAssignments.Where(x => !selectedDepartments.Contains(x.DepartmentId)).ToList();
        var removedShowrooms = user.ShowroomAssignments.Where(x => !selectedShowrooms.Contains(x.ShowroomId)).ToList();
        db.UserDepartments.RemoveRange(removedDepartments);
        db.UserShowrooms.RemoveRange(removedShowrooms);
        foreach (var departmentId in selectedDepartments.Where(x => user.DepartmentAssignments.All(a => a.DepartmentId != x)))
            user.DepartmentAssignments.Add(new UserDepartment { UserId = id, DepartmentId = departmentId });
        foreach (var showroomId in selectedShowrooms.Where(x => user.ShowroomAssignments.All(a => a.ShowroomId != x)))
            user.ShowroomAssignments.Add(new UserShowroom { UserId = id, ShowroomId = showroomId });
        // Keep legacy single-value columns synchronized for compatibility with older app code.
        user.DepartmentId = selectedDepartments.Length > 0 ? selectedDepartments[0] : (int?)null;
        user.ShowroomId = selectedShowrooms.Length > 0 ? selectedShowrooms[0] : (int?)null;
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "User assignment updated", id.ToString(),
            $"{role}; reportingManager={reportingManagerId?.ToString() ?? "none"}; previousReportingManager={previousManagerId?.ToString() ?? "none"}; departments={string.Join(",", selectedDepartments)}; showrooms={string.Join(",", selectedShowrooms)}", "Users");
        await transaction.CommitAsync();
        TempData["Success"] = "User role, department, showroom and Reporting Manager assignments updated.";
        return RedirectToAction(nameof(Users));
    }

    [Authorize(Policy = "organization.manage")]
    public async Task<IActionResult> Organization()
    {
        ViewBag.Departments = await db.Departments.OrderBy(x => x.Name).ToListAsync();
        ViewBag.Showrooms = await db.Showrooms.OrderBy(x => x.Name).ToListAsync();
        ViewBag.Roles = await db.Roles.OrderBy(x => x.Name).ToListAsync();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "organization.manage")]
    public async Task<IActionResult> SaveDepartment(int? id, string? name, string? shortCode)
    {
        name = (name ?? "").Trim();
        shortCode = string.IsNullOrWhiteSpace(shortCode) ? OrganizationShortCode.Suggest(name) : shortCode.Trim().ToUpperInvariant();
        if (name.Length is < 2 or > 100 || !OrganizationShortCode.IsValid(shortCode))
        { TempData["Error"] = "Enter a valid department name and a 2–12 character alphanumeric shortcode."; return RedirectToAction(nameof(Organization)); }
        var item = id.HasValue ? await db.Departments.FindAsync(id.Value) : new Department { Name = name };
        if (item is null) return NotFound();
        if (id.HasValue && !string.Equals(item.Name, name, StringComparison.Ordinal) &&
            await db.Letters.AnyAsync(x => x.Department == item.Name))
        { TempData["Error"] = "This department is referenced by correspondence. Keep its name unchanged; create a new department for future letters."; return RedirectToAction(nameof(Organization)); }
        if (await db.Departments.AnyAsync(x => x.Name == name && (!id.HasValue || x.Id != id.Value)))
        { TempData["Error"] = "A department with that name already exists."; return RedirectToAction(nameof(Organization)); }
        if (await db.Departments.AnyAsync(x => x.ShortCode == shortCode && (!id.HasValue || x.Id != id.Value)))
        { TempData["Error"] = $"The department shortcode '{shortCode}' is already in use."; return RedirectToAction(nameof(Organization)); }
        item.Name = name;
        item.ShortCode = shortCode;
        if (!id.HasValue) db.Departments.Add(item);
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), id.HasValue ? "Department updated" : "Department created", item.Id.ToString(), $"{name} ({shortCode})", "Organization");
        TempData["Success"] = $"Department saved with shortcode {shortCode}.";
        return RedirectToAction(nameof(Organization));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "organization.manage")]
    public async Task<IActionResult> ToggleDepartment(int id)
    {
        var item = await db.Departments.FindAsync(id); if (item is null) return NotFound();
        if (item.IsActive && (await db.Users.AnyAsync(x => x.DepartmentId == id) || await db.UserDepartments.AnyAsync(x => x.DepartmentId == id)))
        { TempData["Error"] = "This department is assigned to users. Reassign those users before deactivating it."; return RedirectToAction(nameof(Organization)); }
        if (item.IsActive && await db.Letters.AnyAsync(x => x.Department == item.Name))
        { TempData["Error"] = "This department is referenced by correspondence and cannot be deactivated while those records are retained."; return RedirectToAction(nameof(Organization)); }
        item.IsActive = !item.IsActive; await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), item.IsActive ? "Department enabled" : "Department disabled", id.ToString(), item.Name, "Organization");
        return RedirectToAction(nameof(Organization));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "organization.manage")]
    public async Task<IActionResult> SaveShowroom(int? id, string? name, string? location, string? shortCode, string? address, string? state, string? gstin, string? phone, string? email, string? addressLine2, string? pinCode, string? website)
    {
        name = (name ?? "").Trim(); location = (location ?? "").Trim();
        address = (address ?? "").Trim(); state = (state ?? "").Trim(); gstin = (gstin ?? "").Trim().ToUpperInvariant(); phone = (phone ?? "").Trim(); email = (email ?? "").Trim();
        addressLine2 = (addressLine2 ?? "").Trim(); pinCode = (pinCode ?? "").Trim(); website = (website ?? "").Trim();
        shortCode = string.IsNullOrWhiteSpace(shortCode) ? OrganizationShortCode.Suggest(name) : shortCode.Trim().ToUpperInvariant();
        if (addressLine2.Length > 500 || (pinCode.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(pinCode, "^[0-9]{6}$")) || website.Length > 254 || website.Any(char.IsWhiteSpace) || name.Length is < 2 or > 150 || location.Length > 200 || address.Length > 500 || state.Length > 100 || gstin.Length > 15 || phone.Length > 30 || email.Length > 254 || (email.Length > 0 && !System.Net.Mail.MailAddress.TryCreate(email, out _)) || !OrganizationShortCode.IsValid(shortCode))
        { TempData["Error"] = "Check showroom name, both address lines, state, six-digit PIN code, GSTIN, phone, email, website and shortcode."; return RedirectToAction(nameof(Organization)); }
        var item = id.HasValue ? await db.Showrooms.FindAsync(id.Value) : new Showroom { Name = name };
        if (item is null) return NotFound();
        if (id.HasValue && !string.Equals(item.Name, name, StringComparison.Ordinal) &&
            await db.Letters.AnyAsync(x => x.Showroom == item.Name))
        { TempData["Error"] = "This showroom is referenced by correspondence. Keep its name unchanged; create a new showroom for future letters."; return RedirectToAction(nameof(Organization)); }
        if (await db.Showrooms.AnyAsync(x => x.Name == name && (!id.HasValue || x.Id != id.Value)))
        { TempData["Error"] = "A showroom with that name already exists."; return RedirectToAction(nameof(Organization)); }
        if (await db.Showrooms.AnyAsync(x => x.ShortCode == shortCode && (!id.HasValue || x.Id != id.Value)))
        { TempData["Error"] = $"The showroom shortcode '{shortCode}' is already in use."; return RedirectToAction(nameof(Organization)); }
        item.Name = name; item.ShortCode = shortCode; item.Location = string.IsNullOrWhiteSpace(location) ? null : location; item.Address = string.IsNullOrWhiteSpace(address) ? null : address; item.State = string.IsNullOrWhiteSpace(state) ? null : state; item.GSTIN = string.IsNullOrWhiteSpace(gstin) ? null : gstin; item.Phone = string.IsNullOrWhiteSpace(phone) ? null : phone; item.Email = string.IsNullOrWhiteSpace(email) ? null : email;
        item.AddressLine2 = string.IsNullOrWhiteSpace(addressLine2) ? null : addressLine2;
        item.PinCode = string.IsNullOrWhiteSpace(pinCode) ? null : pinCode;
        item.Website = string.IsNullOrWhiteSpace(website) ? null : website;
        if (!id.HasValue) db.Showrooms.Add(item);
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), id.HasValue ? "Showroom updated" : "Showroom created", item.Id.ToString(),
            $"{name} ({shortCode}); address={item.Address}; addressLine2={item.AddressLine2}; state={item.State}; PIN={item.PinCode}; website={item.Website}; GSTIN={item.GSTIN}; phone={item.Phone}; email={item.Email}", "Organization");
        TempData["Success"] = $"Showroom saved with shortcode {shortCode}.";
        return RedirectToAction(nameof(Organization));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "organization.manage")]
    public async Task<IActionResult> ToggleShowroom(int id)
    {
        var item = await db.Showrooms.FindAsync(id); if (item is null) return NotFound();
        if (item.IsActive && (await db.Users.AnyAsync(x => x.ShowroomId == id) || await db.UserShowrooms.AnyAsync(x => x.ShowroomId == id)))
        { TempData["Error"] = "This showroom is assigned to users. Reassign those users before deactivating it."; return RedirectToAction(nameof(Organization)); }
        if (item.IsActive && await db.Letters.AnyAsync(x => x.Showroom == item.Name))
        { TempData["Error"] = "This showroom is referenced by correspondence and cannot be deactivated while those records are retained."; return RedirectToAction(nameof(Organization)); }
        item.IsActive = !item.IsActive; await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), item.IsActive ? "Showroom enabled" : "Showroom disabled", id.ToString(), item.Name, "Organization");
        return RedirectToAction(nameof(Organization));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "superadmin")]
    public async Task<IActionResult> SaveRole(int? id, string? name, string? permissionProfile, string[]? permissions)
    {
        name = (name ?? "").Trim();
        var isCustom = permissionProfile == "Custom";
        var selectedPermissions = (permissions ?? []).Distinct(StringComparer.Ordinal).ToArray();
        var validProfile = new[] { "Administrator", "User", "ReadOnly", "Custom" }.Contains(permissionProfile ?? "");
        if (name.Length is < 2 or > 80 || !validProfile ||
            (isCustom && !PermissionCatalog.IsValid(selectedPermissions)))
        { TempData["Error"] = "Enter a valid role name and select at least one valid module/action permission for a custom role."; return RedirectToAction(nameof(Organization)); }
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var item = id.HasValue ? await db.Roles.FindAsync(id.Value) : new AppRole { Name = name, PermissionProfile = permissionProfile!, PermissionsJson = "[]" };
        if (item is null) return NotFound();
        if (await db.Roles.AnyAsync(x => x.Name == name && (!id.HasValue || x.Id != id.Value)))
        { TempData["Error"] = "A role with that name already exists."; return RedirectToAction(nameof(Organization)); }
        if (id.HasValue && new[] { "Administrator", "User", "ReadOnly" }.Contains(item.Name) && item.Name != name)
        { TempData["Error"] = "Built-in role names cannot be renamed."; return RedirectToAction(nameof(Organization)); }
        if (new[] { "Administrator", "User", "ReadOnly" }.Contains(item.Name) && permissionProfile != item.Name)
        { TempData["Error"] = "Built-in roles must retain their matching permission profile."; return RedirectToAction(nameof(Organization)); }
        if (item.PermissionProfile == "Administrator" && permissionProfile != "Administrator" &&
            await db.Roles.CountAsync(x => x.IsActive && x.PermissionProfile == "Administrator") <= 1)
        { TempData["Error"] = "At least one active Administrator permission profile must remain."; return RedirectToAction(nameof(Organization)); }
        var previousName = item.Name;
        var proposedPermissionsJson = PermissionCatalog.Serialize(isCustom ? selectedPermissions : PermissionCatalog.Defaults(permissionProfile!));
        if (!PermissionCatalog.Parse(proposedPermissionsJson).Contains("letters.approve", StringComparer.Ordinal) &&
            await db.Letters.AnyAsync(x => x.Status == "Pending Approval" &&
                db.Users.Any(u => u.Id == x.ApproverUserId && u.Role == previousName)))
        {
            TempData["Error"] = "This role is assigned to users with pending approvals. Preserve approval permission or resolve/reassign those approvals first.";
            return RedirectToAction(nameof(Organization));
        }
        if (!PermissionCatalog.Parse(proposedPermissionsJson).Contains("letters.approve", StringComparer.Ordinal) &&
            await db.Users.AnyAsync(u => u.IsActive && u.Role == previousName &&
                db.Users.Any(report => report.IsActive && report.ReportingManagerId == u.Id)))
        {
            TempData["Error"] = "This role is assigned to active Reporting Managers. Preserve approval permission or reassign their direct reports first.";
            return RedirectToAction(nameof(Organization));
        }
        item.Name = name;
        item.PermissionProfile = permissionProfile!;
        item.PermissionsJson = proposedPermissionsJson;
        if (!id.HasValue) db.Roles.Add(item);
        else if (previousName != name)
        {
            var assignedUsers = await db.Users.Where(x => x.Role == previousName).ToListAsync();
            foreach (var assignedUser in assignedUsers) assignedUser.Role = name;
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), id.HasValue ? "Role updated" : "Role created", item.Id.ToString(), $"{name} ({permissionProfile}) permissions={item.PermissionsJson}", "Roles");
        await transaction.CommitAsync();
        TempData["Success"] = "Role and permissions saved. Changes take effect on the user's next request.";
        return RedirectToAction(nameof(Organization));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "superadmin")]
    public async Task<IActionResult> ToggleRole(int id)
    {
        var item = await db.Roles.FindAsync(id); if (item is null) return NotFound();
        if (await db.Users.AnyAsync(x => x.Role == item.Name))
        { TempData["Error"] = "This role is assigned to users. Reassign those users before disabling it."; return RedirectToAction(nameof(Organization)); }
        if (item.PermissionProfile == "Administrator" && await db.Roles.CountAsync(x => x.IsActive && x.PermissionProfile == "Administrator") <= 1)
        { TempData["Error"] = "At least one active Administrator role must remain."; return RedirectToAction(nameof(Organization)); }
        item.IsActive = !item.IsActive; await db.SaveChangesAsync();
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), item.IsActive ? "Role enabled" : "Role disabled", id.ToString(), item.Name, "Roles");
        return RedirectToAction(nameof(Organization));
    }

    [HttpGet]
    [Authorize(Policy = "settings.manage")]
    public async Task<IActionResult> Letterhead()
    {
        var model = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive)
            ?? new LetterHead { Name = "Default", HeaderHtml = "", FooterHtml = "" };
        model.PlaceholderLayoutJson = LetterheadPlaceholderLayout.NormalizeJson(model.PlaceholderLayoutJson);
        ViewBag.HasCompanyLogo = LogoExists();
        ViewBag.HasTemplateArtwork = !string.IsNullOrWhiteSpace(model.TemplateArtworkPath) &&
            System.IO.File.Exists(Path.Combine(BrandingDirectory, model.TemplateArtworkPath));
        ViewBag.TemplateArtworkUrl = Url.Action(nameof(LetterheadArtwork), "Admin");
        LetterheadPlaceholderLayout previewLayout;
        try { previewLayout = System.Text.Json.JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(model.PlaceholderLayoutJson) ?? LetterheadPlaceholderLayout.Default; }
        catch (System.Text.Json.JsonException) { previewLayout = LetterheadPlaceholderLayout.Default; }
        ViewBag.HasSemanticShowroomPlaceholders = previewLayout.Elements.Any(x => x.Binding.StartsWith("showroom.", StringComparison.Ordinal));
        ViewBag.EffectiveBodyTopMarginMm = previewLayout.ResolveContentStartMm(model.BodyTopMarginMm);
        ViewBag.EffectiveBodyBottomMarginMm = previewLayout.ResolveContentBottomMm(model.BodyBottomMarginMm);
        ViewBag.Showrooms = await db.Showrooms.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(2 * 1024 * 1024)]
    [Authorize(Policy = "settings.manage")]
    public async Task<IActionResult> UploadCompanyLogo(IFormFile? logo)
    {
        if (logo is null || logo.Length == 0 || logo.Length > 2 * 1024 * 1024)
        {
            TempData["Error"] = "Choose a logo file smaller than 2 MB.";
            return RedirectToAction(nameof(Letterhead));
        }

        var header = new byte[12];
        await using (var input = logo.OpenReadStream())
        {
            var read = await input.ReadAsync(header);
            var png = read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var jpeg = read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
            var webp = read >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8);
            if (!png && !jpeg && !webp)
            {
                TempData["Error"] = "Logo must be a valid PNG, JPEG or WebP image.";
                return RedirectToAction(nameof(Letterhead));
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(BrandingPath)!);
        await using (var output = System.IO.File.Create(BrandingPath))
        await using (var input = logo.OpenReadStream())
            await input.CopyToAsync(output);

        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Company logo updated", "branding", null, "Settings");
        TempData["Success"] = "Company logo uploaded successfully.";
        return RedirectToAction(nameof(Letterhead));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(30 * 1024 * 1024)]
    [Authorize(Policy = "superadmin")]
    public async Task<IActionResult> UploadLetterheadArtwork(IFormFile? artwork)
    {
        if (artwork is null || artwork.Length < 24 || artwork.Length > 30 * 1024 * 1024)
        { TempData["Error"] = "Choose an A4 portrait PNG between 24 bytes and 30 MB."; return RedirectToAction(nameof(Letterhead)); }
        var header = new byte[24];
        await using (var input = artwork.OpenReadStream())
        {
            var read = 0;
            while (read < header.Length)
            {
                var count = await input.ReadAsync(header.AsMemory(read));
                if (count == 0) break;
                read += count;
            }
            var isPng = read == 24 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            if (!isPng) { TempData["Error"] = "The master artwork must be a PNG exported from the approved CorelDRAW file."; return RedirectToAction(nameof(Letterhead)); }
            var width = (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(16, 4));
            var height = (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(20, 4));
            var ratio = height > 0 ? width / (double)height : 0;
            if (width < 2480 || height < 3508 || width > 4961 || height > 7016 || Math.Abs(ratio - (210d / 297d)) > 0.01)
            { TempData["Error"] = "Artwork must be A4 portrait between 300 and 600 DPI (2480 × 3508 to 4961 × 7016 px)."; return RedirectToAction(nameof(Letterhead)); }
        }
        var current = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
        if (current is null) { current = new LetterHead { Name = "Jayalakshmi Silks — Default" }; db.LetterHeads.Add(current); }
        Directory.CreateDirectory(BrandingDirectory);
        var fileName = $"letterhead-master-{Guid.NewGuid():N}.png";
        var destination = Path.Combine(BrandingDirectory, fileName);
        var temporary = destination + ".upload";
        try
        {
            await using (var output = System.IO.File.Create(temporary))
            await using (var input = artwork.OpenReadStream()) await input.CopyToAsync(output);
            System.IO.File.Move(temporary, destination);
            current.TemplateArtworkPath = fileName;
            await db.SaveChangesAsync();
        }
        catch
        {
            if (System.IO.File.Exists(temporary)) System.IO.File.Delete(temporary);
            if (System.IO.File.Exists(destination)) System.IO.File.Delete(destination);
            throw;
        }
        // Keep the previous version: approved letters may still reference it
        // through their immutable LetterheadSnapshotJson until their PDF is pinned.
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Letterhead master artwork replaced", current.Id.ToString(), "A4 portrait PNG; " + artwork.Length + " bytes", "Settings");
        TempData["Success"] = "The shared A4 letterhead master artwork has been replaced.";
        return RedirectToAction(nameof(Letterhead));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "superadmin")]
    public async Task<IActionResult> RemoveLetterheadArtwork()
    {
        var current = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
        if (current is not null && !string.IsNullOrWhiteSpace(current.TemplateArtworkPath))
        {
            current.TemplateArtworkPath = null;
            await db.SaveChangesAsync();
            // Retain the previous asset because issued letters may still reference it.
            await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Letterhead master artwork removed", current.Id.ToString(), "Built-in fallback restored; historical asset retained", "Settings");
        }
        TempData["Success"] = "The uploaded master artwork was removed. The built-in fallback template is active.";
        return RedirectToAction(nameof(Letterhead));
    }

    [HttpGet]
    [Authorize(Policy = "letterhead.artwork.view")]
    public async Task<IActionResult> LetterheadArtwork(string? asset = null)
    {
        var path = string.IsNullOrWhiteSpace(asset)
            ? await db.LetterHeads.AsNoTracking().Where(x => x.IsActive).Select(x => x.TemplateArtworkPath).FirstOrDefaultAsync()
            : asset;
        if (!string.IsNullOrWhiteSpace(path) && (path.Contains('/') || path.Contains('\\') || !string.Equals(Path.GetFileName(path), path, StringComparison.Ordinal)))
            return BadRequest();
        if (string.IsNullOrWhiteSpace(path)) return NotFound();
        var fullPath = Path.Combine(BrandingDirectory, path);
        if (!System.IO.File.Exists(fullPath)) return NotFound();
        Response.Headers["Cache-Control"] = "private, max-age=300";
        return PhysicalFile(fullPath, "image/png");
    }
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "settings.manage")]
    public async Task<IActionResult> RemoveCompanyLogo()
    {
        if (LogoExists()) System.IO.File.Delete(BrandingPath);
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Company logo removed", "branding", null, "Settings");
        TempData["Success"] = "Company logo removed.";
        return RedirectToAction(nameof(Letterhead));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult CompanyLogo()
    {
        if (!LogoExists()) return NotFound();
        var bytes = System.IO.File.ReadAllBytes(BrandingPath);
        var mime = bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) ? "image/webp"
            : bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 ? "image/jpeg" : "image/png";
        return File(bytes, mime);
    }

    private bool LogoExists() => System.IO.File.Exists(BrandingPath);

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "superadmin")]
    public async Task<IActionResult> Letterhead(LetterHead input)
    {
        var current = await db.LetterHeads.FirstOrDefaultAsync(x => x.IsActive);
        if (current is null)
        {
            current = new LetterHead { Name = "Jayalakshmi Silks — Default" };
            db.LetterHeads.Add(current);
        }

        if (User.IsInRole("Superadmin"))
        {
            try
            {
                var layout = System.Text.Json.JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(input.PlaceholderLayoutJson ?? "");
                if (layout is null || !LetterheadPlaceholderLayout.IsValid(layout))
                {
                    TempData["Error"] = "The placeholder layout is invalid. Check the element positions, dimensions, bindings and formatting.";
                    return RedirectToAction(nameof(Letterhead));
                }
                current.PlaceholderLayoutJson = LetterheadPlaceholderLayout.NormalizeJson(input.PlaceholderLayoutJson);
            }
            catch (System.Text.Json.JsonException)
            {
                TempData["Error"] = "The placeholder layout data could not be read. Reset the sample layout and try again.";
                return RedirectToAction(nameof(Letterhead));
            }
        }
        if (User.IsInRole("Superadmin"))
        {
            if (input.HeaderDetailsLeftPercent is < 0 or > 95 ||
                input.HeaderDetailsTopPercent is < 0 or > 20 ||
                input.HeaderDetailsWidthPercent is < 5 or > 34 ||
                input.HeaderDetailsHeightPercent is < 5 or > 14 ||
                input.HeaderDetailsFontSizePt is < 5 or > 12 ||
                input.BodyTopMarginMm is < 30 or > 220 ||
                input.BodyBottomMarginMm is < 15 or > 80 ||
                input.HeaderDetailsAlignment is not ("left" or "center" or "right") ||
                !System.Text.RegularExpressions.Regex.IsMatch(input.HeaderDetailsColor ?? "", "^#[0-9A-Fa-f]{6}$"))
            {
                TempData["Error"] = "Check the letterhead placeholder position, size, font and colour values.";
                return RedirectToAction(nameof(Letterhead));
            }
            var validatedLayout = System.Text.Json.JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(current.PlaceholderLayoutJson)
                ?? LetterheadPlaceholderLayout.Default;
            if (validatedLayout.ResolveContentStartMm(input.BodyTopMarginMm) +
                validatedLayout.ResolveContentBottomMm(input.BodyBottomMarginMm) > 272)
            {
                TempData["Error"] = "The content start and end boundaries must leave at least 25 mm for flowing letter content.";
                return RedirectToAction(nameof(Letterhead));
            }
            current.HeaderDetailsLeftPercent = input.HeaderDetailsLeftPercent;
            current.HeaderDetailsTopPercent = input.HeaderDetailsTopPercent;
            current.HeaderDetailsWidthPercent = input.HeaderDetailsWidthPercent;
            current.HeaderDetailsHeightPercent = input.HeaderDetailsHeightPercent;
            current.HeaderDetailsFontSizePt = input.HeaderDetailsFontSizePt;
            current.HeaderDetailsColor = (input.HeaderDetailsColor ?? "#FFFFFF").ToUpperInvariant();
            current.HeaderDetailsAlignment = input.HeaderDetailsAlignment;
            current.BodyTopMarginMm = input.BodyTopMarginMm;
            current.BodyBottomMarginMm = input.BodyBottomMarginMm;
        }
        if (User.IsInRole("Superadmin"))
        {
            current.FooterLocations = (input.FooterLocations ?? "").Trim();
            current.CompanyGSTIN = (input.CompanyGSTIN ?? "").Trim().ToUpperInvariant();
            current.CompanyCIN = (input.CompanyCIN ?? "").Trim().ToUpperInvariant();
            if (current.FooterLocations.Length > 250 || current.CompanyGSTIN.Length > 30 || current.CompanyCIN.Length > 30)
            {
                TempData["Error"] = "Corporate footer fields exceed their allowed lengths.";
                return RedirectToAction(nameof(Letterhead));
            }
            if (!ReferenceNumberService.IsValidFormat(input.ReferenceFormat) ||
                !ReferenceNumberService.IsValidPrefix(input.ReferencePrefix) ||
                input.ReferenceSequencePadding is < 1 or > 12)
            {
                TempData["Error"] = "Reference format must include each supported token exactly once. Prefix must be 1–20 letters, numbers, hyphens or underscores; sequence padding must be 1–12.";
                return RedirectToAction(nameof(Letterhead));
            }
            current.ReferenceFormat = input.ReferenceFormat.Trim();
            current.ReferencePrefix = input.ReferencePrefix.Trim();
            current.ReferenceSequencePadding = input.ReferenceSequencePadding;
        }
        await db.SaveChangesAsync();
        var layoutDigest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(current.PlaceholderLayoutJson)));
        await audit.WriteAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Letterhead updated", current.Id.ToString(),
            User.IsInRole("Superadmin")
                ? $"layoutSha256={layoutDigest}; reference={current.ReferenceFormat}; prefix={current.ReferencePrefix}; padding={current.ReferenceSequencePadding}"
                : "permitted letterhead settings", "Settings");
        TempData["Success"] = User.IsInRole("Superadmin")
            ? "Letterhead settings and permitted reference numbering settings saved."
            : "Letterhead settings saved. Reference numbering remains controlled by Superadmin.";
        return RedirectToAction(nameof(Letterhead));
    }

    [Authorize(Policy = "audit.view")]
    public async Task<IActionResult> Audit()
    {
        return View(await db.AuditLogs.OrderByDescending(x => x.PerformedDate).Take(500).ToListAsync());
    }
    private async Task AcquireSuperadminGovernanceLockAsync()
    {
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(742901002)");
    }

    private async Task<bool> CanBeReportingManagerAsync(int managerId)
    {
        var manager = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == managerId);
        if (manager is null || !manager.IsActive) return false;
        if (manager.IsSuperAdmin) return true;
        var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(x => x.Name == manager.Role && x.IsActive);
        var permissions = PermissionCatalog.Parse(role?.PermissionsJson);
        if (permissions.Length == 0 && role is not null)
            permissions = PermissionCatalog.Defaults(role.PermissionProfile);
        return permissions.Contains("letters.approve", StringComparer.Ordinal);
    }

    private async Task<bool> WouldCreateReportingCycleAsync(int userId, int? managerId)
    {
        var visited = new HashSet<int> { userId };
        var currentId = managerId;
        while (currentId.HasValue)
        {
            if (!visited.Add(currentId.Value)) return true;
            currentId = await db.Users.AsNoTracking()
                .Where(x => x.Id == currentId.Value)
                .Select(x => x.ReportingManagerId)
                .SingleOrDefaultAsync();
        }
        return false;
    }

    private bool CanAssignRole(AppRole role)
    {
        if (User.IsInRole("Superadmin")) return true;

        var targetPermissions = PermissionCatalog.Parse(role.PermissionsJson).ToHashSet(StringComparer.Ordinal);
        if ((role.PermissionProfile is "User" or "ReadOnly") &&
            targetPermissions.SetEquals(PermissionCatalog.Defaults(role.PermissionProfile)))
            return true; // Preserve the standard non-admin onboarding roles.

        var callerPermissions = User.FindAll(PermissionCatalog.ClaimType)
            .Select(x => x.Value).ToHashSet(StringComparer.Ordinal);
        return targetPermissions.All(callerPermissions.Contains);
    }


}
