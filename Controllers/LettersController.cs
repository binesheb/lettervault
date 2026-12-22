using System.Security.Claims;
using Ganss.Xss;
using LetterVault.Data;
using LetterVault.Models;
using LetterVault.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Controllers;
[Authorize(Policy = "letters.view")]
public class LettersController(AppDbContext db, ReferenceNumberService numbering, AuditService audit,
    PdfService pdf, LetterAccessService access, IWebHostEnvironment environment, IConfiguration configuration) : Controller
{
    public async Task<IActionResult> Index(string? q, string? department, string? showroom, string? creator,
        string? status, DateTime? from, DateTime? to, int page = 1)
    {
        var query = await access.ApplyAsync(db.Letters.Include(x => x.CreatedBy), User);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(x => (x.ReferenceNo != null && x.ReferenceNo.Contains(q)) || x.Subject.Contains(q) || x.Department.Contains(q)
                || x.Showroom.Contains(q) || (x.CreatedBy != null && x.CreatedBy.Username.Contains(q)));
        if (!string.IsNullOrWhiteSpace(department)) query = query.Where(x => x.Department == department);
        if (!string.IsNullOrWhiteSpace(showroom)) query = query.Where(x => x.Showroom == showroom);
        if (!string.IsNullOrWhiteSpace(creator)) query = query.Where(x => x.CreatedBy != null && x.CreatedBy.Username.Contains(creator));
        if (status == "Archived") query = query.Where(x => x.Status == "Archived");
        else if (status is "Draft" or "Pending Approval" or "Rejected" or "Approved")
            query = query.Where(x => x.Status == status);
        else if (status != "All") query = query.Where(x => x.Status != "Archived");
        if (from.HasValue) query = query.Where(x => x.LetterDate >= from.Value.Date);
        if (to.HasValue) query = query.Where(x => x.LetterDate < to.Value.Date.AddDays(1));
        const int pageSize = 25;
        var totalRecords = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalRecords / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        ViewBag.Query = q; ViewBag.Department = department; ViewBag.Showroom = showroom;
        ViewBag.Creator = creator; ViewBag.Status = status ?? "Active";
        ViewBag.From = from?.ToString("yyyy-MM-dd"); ViewBag.To = to?.ToString("yyyy-MM-dd");
        ViewBag.Page = page; ViewBag.TotalPages = totalPages; ViewBag.TotalRecords = totalRecords;
        return View(await query.OrderByDescending(x => x.CreatedDate).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadContentImage(IFormFile? upload)
    {
        if (!User.IsInRole("Superadmin") && !User.HasClaim("LetterVault.Permission", "letters.create") && !User.HasClaim("LetterVault.Permission", "letters.edit")) return Forbid();
        if (upload is null || upload.Length is < 24 or > ContentImageStorage.MaxFileBytes) return BadRequest(new { error = "Choose a PNG or JPEG image no larger than 5 MB." });
        await using var input = upload.OpenReadStream();
        using var buffer = new MemoryStream((int)upload.Length);
        await input.CopyToAsync(buffer, HttpContext.RequestAborted);
        var bytes = buffer.ToArray();
        if (!ContentImageStorage.TryValidate(bytes, out var extension, out _)) return BadRequest(new { error = "The uploaded file is not a supported PNG or JPEG image." });
        var userId = CurrentUserId();
        var fileName = $"{userId}-{Guid.NewGuid():N}{extension}";
        var directory = ContentImageStorage.GetDirectory(configuration, environment);
        Directory.CreateDirectory(directory);
        await System.IO.File.WriteAllBytesAsync(Path.Combine(directory, fileName), bytes, HttpContext.RequestAborted);
        await audit.WriteAsync(userId, "Correspondence image uploaded", fileName, $"bytes={bytes.Length}");
        return Ok(new { url = $"/Letters/ContentImage/{fileName}" });
    }

    [HttpGet("/Letters/ContentImage/{fileName}")]
    public async Task<IActionResult> ContentImage(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 80 || fileName.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '.') || !(fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))) return NotFound();
        var userId = CurrentUserId();
        var imageUrl = $"/Letters/ContentImage/{fileName}";
        var accessibleLetters = await access.ApplyAsync(db.Letters.AsNoTracking(), User);
        var isReferenced = await accessibleLetters.AnyAsync(letter => letter.ContentHtml.Contains(imageUrl));
        if (!isReferenced)
            isReferenced = await db.Letters.AsNoTracking().AnyAsync(letter =>
                letter.ApproverUserId == userId && letter.ContentHtml.Contains(imageUrl) &&
                (letter.Status == "Pending Approval" || letter.DecisionById == userId));
        if (!isReferenced && !ContentImageStorage.IsOwnedFileName(fileName, userId)) return NotFound();
        var path = Path.Combine(ContentImageStorage.GetDirectory(configuration, environment), fileName);
        if (!System.IO.File.Exists(path)) return NotFound();
        var bytes = await System.IO.File.ReadAllBytesAsync(path, HttpContext.RequestAborted);
        if (!ContentImageStorage.TryValidate(bytes, out _, out var contentType)) return NotFound();
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(bytes, contentType);
    }
    [HttpGet, Authorize(Policy = "letters.approve")]
    public async Task<IActionResult> Approvals()
    {
        var userId = CurrentUserId();
        var items = await db.Letters.AsNoTracking().Include(x => x.CreatedBy)
            .Where(x => x.Status == "Pending Approval" && x.ApproverUserId == userId)
            .OrderBy(x => x.SubmittedDate).ToListAsync();
        return View(items);
    }

    [HttpGet, Authorize(Policy = "letters.create")]
    public async Task<IActionResult> Create()
    {
        var departments = await GetAvailableDepartmentsAsync();
        var showrooms = await GetAvailableShowroomsAsync();
        var model = new Letter { ReferenceNo = null, Department = departments.Count == 1 ? departments[0].Name : "",
            Showroom = showrooms.Count == 1 ? showrooms[0].Name : "", Subject = "", ContentHtml = "" };
        await SetPreviewBrandingAsync(model.Showroom);
        return View(model);
    }

    [HttpPost, Authorize(Policy = "letters.create"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Letter input)
    {
        input.LetterDate = DateTime.SpecifyKind(input.LetterDate.Date, DateTimeKind.Unspecified);
        ModelState.Remove(nameof(input.ReferenceNo));
        var departments = await GetAvailableDepartmentsAsync();
        var showrooms = await GetAvailableShowroomsAsync();
        if (string.IsNullOrWhiteSpace(input.Department) || !departments.Any(x => x.Name == input.Department.Trim()))
            ModelState.AddModelError(nameof(input.Department), "Select a department assigned to your account.");
        if (string.IsNullOrWhiteSpace(input.Showroom) || !showrooms.Any(x => x.Name == input.Showroom.Trim()))
            ModelState.AddModelError(nameof(input.Showroom), "Select a showroom assigned to your account.");
        if (!ModelState.IsValid)
        {
            ViewBag.Departments = departments;
            ViewBag.Showrooms = showrooms;
            await SetPreviewBrandingAsync(input.Showroom);
            return View(input);
        }
        var userId = CurrentUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var letter = new Letter { ReferenceNo = null, Status = "Draft", LetterDate = input.LetterDate,
            Department = input.Department.Trim(), Showroom = input.Showroom.Trim(), Subject = input.Subject.Trim(),
            ContentHtml = LetterContentSanitizer.Sanitize(input.ContentHtml), CreatedById = userId };
        db.Letters.Add(letter);
        await db.SaveChangesAsync();
        await audit.WriteAsync(userId, "Draft created", letter.Id.ToString(), letter.Subject);
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Details), new { id = letter.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var userId = CurrentUserId();
        var query = await access.ApplyAsync(db.Letters.Include(x => x.CreatedBy).Include(x => x.ModifiedBy)
            .Include(x => x.ApproverUser), User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        // An explicitly assigned approver may review a pending item outside normal scope.
        letter ??= await db.Letters.Include(x => x.CreatedBy).Include(x => x.ModifiedBy).Include(x => x.ApproverUser)
            .FirstOrDefaultAsync(x => x.Id == id && x.ApproverUserId == userId &&
                (x.Status == "Pending Approval" || x.DecisionById == userId));
        if (letter is null) return NotFound();
        // Legacy records may predate write-time sanitization; sanitize again before Html.Raw rendering.
        letter.ContentHtml = LetterContentSanitizer.Sanitize(letter.ContentHtml);
        await SetPreviewBrandingAsync(letter.Showroom, letter.LetterheadSnapshotJson, authorizedLetter: true);
        return View(letter);
    }

    [HttpGet, Authorize(Policy = "letters.edit")]
    public async Task<IActionResult> Edit(int id)
    {
        var query = await access.ApplyAsync(db.Letters, User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (!CanEdit(letter)) return Forbid();
        await SetPreviewBrandingAsync(letter.Showroom);
        return View(letter);
    }

    [HttpPost, Authorize(Policy = "letters.edit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Letter input)
    {
        input.LetterDate = DateTime.SpecifyKind(input.LetterDate.Date, DateTimeKind.Unspecified);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var query = await access.ApplyAsync(db.Letters, User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) return NotFound();
        if (!CanEdit(letter)) return Forbid();
        ModelState.Remove(nameof(input.ReferenceNo));
        var departments = await GetAvailableDepartmentsAsync();
        var showrooms = await GetAvailableShowroomsAsync();
        if (string.IsNullOrWhiteSpace(input.Department) || !departments.Any(x => x.Name == input.Department.Trim()))
            ModelState.AddModelError(nameof(input.Department), "Select a department assigned to your account.");
        if (string.IsNullOrWhiteSpace(input.Showroom) || !showrooms.Any(x => x.Name == input.Showroom.Trim()))
            ModelState.AddModelError(nameof(input.Showroom), "Select a showroom assigned to your account.");
        if (!ModelState.IsValid) { await SetPreviewBrandingAsync(input.Showroom); return View(input); }
        letter.LetterDate = input.LetterDate; letter.Department = input.Department.Trim();
        letter.Showroom = input.Showroom.Trim(); letter.Subject = input.Subject.Trim();
        letter.ContentHtml = LetterContentSanitizer.Sanitize(input.ContentHtml);
        letter.ModifiedById = CurrentUserId(); letter.ModifiedDate = DateTime.UtcNow;
        await audit.WriteAsync(letter.ModifiedById.Value, "Draft updated", letter.Id.ToString(), letter.Subject);
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = "letters.archive"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var scopedLetters = await access.ApplyAsync(db.Letters, User);
        var letter = await scopedLetters.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) { await transaction.RollbackAsync(); return NotFound(); }
        if (letter.Status == "Approved")
        {
            letter.Status = "Archived";
            await audit.WriteAsync(CurrentUserId(), "Archived", id.ToString(), letter.ReferenceNo);
            await transaction.CommitAsync();
        }
        else
        {
            await transaction.RollbackAsync();
            if (letter.Status != "Archived") TempData["Error"] = "Only approved correspondence can be archived.";
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = "letters.archive"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var scopedLetters = await access.ApplyAsync(db.Letters, User);
        var letter = await scopedLetters.FirstOrDefaultAsync(x => x.Id == id);
        if (letter is null) { await transaction.RollbackAsync(); return NotFound(); }
        if (letter.Status == "Archived")
        {
            letter.Status = "Approved";
            await audit.WriteAsync(CurrentUserId(), "Restored", id.ToString(), letter.ReferenceNo);
            await transaction.CommitAsync();
        }
        else await transaction.RollbackAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet, Authorize(Policy = "letters.pdf")]
    public async Task<IActionResult> Pdf(int id)
    {
        var userId = CurrentUserId();
        var query = await access.ApplyAsync(db.Letters, User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        // An approver may retrieve a final PDF for a letter they personally decided,
        // even if its department/showroom is outside their normal shared-data scope.
        letter ??= await db.Letters.FirstOrDefaultAsync(x => x.Id == id &&
            x.ApproverUserId == userId && x.DecisionById == userId &&
            (x.Status == "Approved" || x.Status == "Archived"));
        if (letter is null) return NotFound();
        if (letter.Status is not ("Approved" or "Archived") || string.IsNullOrWhiteSpace(letter.ReferenceNo)) return NotFound();
        var bytes = await GetIssuedPdfAsync(letter);
        await audit.WriteAsync(CurrentUserId(), "PDF downloaded", id.ToString(), letter.ReferenceNo);
        return File(bytes, "application/pdf", $"{letter.ReferenceNo.Replace('/', '-')}.pdf");
    }

    [HttpGet, Authorize(Policy = "letters.pdf")]
    public async Task<IActionResult> PreviewPdf(int id)
    {
        var userId = CurrentUserId();
        var query = await access.ApplyAsync(db.Letters, User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        letter ??= await db.Letters.FirstOrDefaultAsync(x => x.Id == id && x.ApproverUserId == userId && x.DecisionById == userId && (x.Status == "Approved" || x.Status == "Archived"));
        if (letter is null || letter.Status is not ("Approved" or "Archived") || string.IsNullOrWhiteSpace(letter.ReferenceNo)) return NotFound();
        var bytes = await GetIssuedPdfAsync(letter);
        return File(bytes, "application/pdf");
    }
    [HttpGet, Authorize(Policy = "letters.pdf")]
    public async Task<IActionResult> Print(int id)
    {
        var userId = CurrentUserId();
        var query = await access.ApplyAsync(db.Letters, User);
        var letter = await query.FirstOrDefaultAsync(x => x.Id == id);
        letter ??= await db.Letters.FirstOrDefaultAsync(x => x.Id == id && x.ApproverUserId == userId && x.DecisionById == userId && (x.Status == "Approved" || x.Status == "Archived"));
        if (letter is null || letter.Status is not ("Approved" or "Archived") || string.IsNullOrWhiteSpace(letter.ReferenceNo)) return NotFound();
        var bytes = await GetIssuedPdfAsync(letter);
        var layoutSnapshot = LetterheadRenderSnapshot.FromJson(letter.LetterheadSnapshotJson, null);
        var printLayout = System.Text.Json.JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(layoutSnapshot.PlaceholderLayoutJson ?? LetterheadPlaceholderLayout.EmptyJson);
        if (!string.IsNullOrWhiteSpace(letter.LetterheadSnapshotJson) && printLayout?.HasLabeledAttribution == true &&
            printLayout.Elements.Any(x => x.Binding == "letter.printedBy" && x.Visible))
        {
            var printer = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId);
            bytes = await pdf.GenerateAsync(letter, LetterheadPlaceholderLayout.PersonName(printer));
        }
        await audit.WriteAsync(userId, "PDF opened for printing", id.ToString(), letter.ReferenceNo);
        return File(bytes, "application/pdf");
    }
    [HttpPost, Authorize(Policy = "letters.create"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitForApproval(int id)
    {
        var userId = CurrentUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var letter = await db.Letters.FromSqlInterpolated($"SELECT * FROM \"Letters\" WHERE \"Id\" = {id} FOR UPDATE")
            .FirstOrDefaultAsync();
        if (letter is null || letter.CreatedById != userId)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }
        if (letter.Status is not ("Draft" or "Rejected") || !string.IsNullOrWhiteSpace(letter.ReferenceNo))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Only an unnumbered draft or rejected letter can be submitted.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var creator = await db.Users.FromSqlInterpolated($"SELECT * FROM \"Users\" WHERE \"Id\" = {userId} FOR UPDATE")
            .SingleOrDefaultAsync();
        if (creator is null || !creator.IsActive)
        {
            await transaction.RollbackAsync();
            return Forbid();
        }
        var managerId = creator.ReportingManagerId;
        if (managerId.HasValue)
        {
            var manager = await db.Users.FromSqlInterpolated($"SELECT * FROM \"Users\" WHERE \"Id\" = {managerId.Value} FOR UPDATE")
                .SingleOrDefaultAsync();
            if (manager is null || !manager.IsActive)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Your Reporting Manager is inactive. Contact an administrator to reassign the manager before submitting.";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (!manager.IsSuperAdmin)
            {
                var managerRole = await db.Roles.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.Name == manager.Role && x.IsActive);
                var managerPermissions = PermissionCatalog.Parse(managerRole?.PermissionsJson);
                if (managerPermissions.Length == 0 && managerRole is not null)
                    managerPermissions = PermissionCatalog.Defaults(managerRole.PermissionProfile);
                if (!managerPermissions.Contains("letters.approve", StringComparer.Ordinal))
                {
                    await transaction.RollbackAsync();
                    TempData["Error"] = "Your Reporting Manager does not currently have approval permission. Contact an administrator.";
                    return RedirectToAction(nameof(Details), new { id });
                }
            }
        }

        letter.ApproverUserId = ApprovalPolicy.ResolveApproverId(userId, managerId);
        letter.SubmittedDate = DateTime.UtcNow;
        letter.DecisionById = null;
        letter.DecisionDate = null;
        letter.RejectionReason = null;
        letter.Status = "Pending Approval";
        await audit.WriteAsync(userId, "Submitted for approval", id.ToString(),
            $"ApproverUserId={letter.ApproverUserId}; managerAssigned={managerId.HasValue}");
        await transaction.CommitAsync();
        TempData["Success"] = managerId.HasValue
            ? "Letter submitted to your Reporting Manager for approval."
            : "No Reporting Manager is assigned. You can approve this draft yourself.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "letters.approve")]
    public async Task<IActionResult> Approve(int id)
    {
        var userId = CurrentUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var letter = await db.Letters.FromSqlInterpolated($"SELECT * FROM \"Letters\" WHERE \"Id\" = {id} FOR UPDATE")
            .FirstOrDefaultAsync();
        if (letter is null) { await transaction.RollbackAsync(); return NotFound(); }
        if (!ApprovalPolicy.CanDecide(userId, letter.ApproverUserId, letter.Status))
        {
            await transaction.RollbackAsync();
            return Forbid();
        }
        if (!string.IsNullOrWhiteSpace(letter.ReferenceNo))
        {
            await transaction.RollbackAsync();
            return Conflict("A pending letter already has a reference number.");
        }
        var activeLetterhead = await db.LetterHeads.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive);
        var approvedShowroom = await db.Showrooms.AsNoTracking().FirstOrDefaultAsync(x => x.Name == letter.Showroom);
        var preparedUser = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == letter.CreatedById);
        var approvedUser = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId);
        letter.LetterheadSnapshotJson = System.Text.Json.JsonSerializer.Serialize(
            LetterheadRenderSnapshot.From(activeLetterhead, configuration["LETTERVAULT_COMPANY_NAME"]) with
            { ShowroomAddressBlock = Showroom.FormatLetterheadAddress(approvedShowroom, letter.Showroom),
                PreparedByName = LetterheadPlaceholderLayout.PersonName(preparedUser),
                ApprovedByName = LetterheadPlaceholderLayout.PersonName(approvedUser) });
        var reference = await numbering.NextAsync(letter.LetterDate, letter.Showroom, letter.Department);
        letter.ReferenceNo = reference;
        letter.Status = "Approved";
        letter.DecisionById = userId;
        letter.DecisionDate = DateTime.UtcNow;
        letter.RejectionReason = null;
        await audit.WriteAsync(userId, "Approved", id.ToString(), $"ReferenceNo={reference}");
        await transaction.CommitAsync();
        try { await StorePdfAsync(letter); }
        catch (Exception ex) { HttpContext.RequestServices.GetRequiredService<ILogger<LettersController>>()
            .LogError(ex, "Approved letter {LetterId} reference {ReferenceNo} but PDF generation/storage failed.", id, reference); }
        TempData["Success"] = $"Letter approved and reference {reference} assigned.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = "letters.approve")]
    public async Task<IActionResult> Reject(int id, string? reason)
    {
        reason = (reason ?? "").Trim();
        if (reason.Length is < 3 or > 2000)
        {
            TempData["Error"] = "Enter a rejection reason between 3 and 2,000 characters.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var userId = CurrentUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var letter = await db.Letters.FromSqlInterpolated($"SELECT * FROM \"Letters\" WHERE \"Id\" = {id} FOR UPDATE")
            .FirstOrDefaultAsync();
        if (letter is null) { await transaction.RollbackAsync(); return NotFound(); }
        if (!ApprovalPolicy.CanDecide(userId, letter.ApproverUserId, letter.Status))
        { await transaction.RollbackAsync(); return Forbid(); }
        letter.Status = "Rejected";
        letter.DecisionById = userId;
        letter.DecisionDate = DateTime.UtcNow;
        letter.RejectionReason = reason;
        await audit.WriteAsync(userId, "Rejected", id.ToString(), reason);
        await transaction.CommitAsync();
        TempData["Success"] = "Letter returned to its creator with the rejection reason.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<List<Department>> GetAvailableDepartmentsAsync()
    {
        var query = db.Departments.AsNoTracking().Where(x => x.IsActive);
        if (!User.IsInRole("Superadmin"))
        {
            var uid = CurrentUserId();
            query = query.Where(x => db.UserDepartments.Any(a => a.UserId == uid && a.DepartmentId == x.Id)
                || db.Users.Any(u => u.Id == uid && u.DepartmentId == x.Id));
        }
        return await query.OrderBy(x => x.Name).ToListAsync();
    }

    private async Task<List<Showroom>> GetAvailableShowroomsAsync()
    {
        var query = db.Showrooms.AsNoTracking().Where(x => x.IsActive);
        if (!User.IsInRole("Superadmin"))
        {
            var uid = CurrentUserId();
            query = query.Where(x => db.UserShowrooms.Any(a => a.UserId == uid && a.ShowroomId == x.Id)
                || db.Users.Any(u => u.Id == uid && u.ShowroomId == x.Id));
        }
        return await query.OrderBy(x => x.Name).ToListAsync();
    }

    private async Task SetPreviewBrandingAsync(string? showroomName = null, string? snapshotJson = null, bool authorizedLetter = false)
    {
        var head = await db.LetterHeads.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive);
        var snapshot = string.IsNullOrWhiteSpace(snapshotJson) ? null :
            LetterheadRenderSnapshot.FromJson(snapshotJson, head, configuration["LETTERVAULT_COMPANY_NAME"]);
        var showrooms = await GetAvailableShowroomsAsync();
        ViewBag.Departments = await GetAvailableDepartmentsAsync();
        ViewBag.Showrooms = showrooms;
        ViewBag.PreviewShowroom = showrooms.FirstOrDefault(x => x.Name == showroomName) ??
            (authorizedLetter ? await db.Showrooms.AsNoTracking().FirstOrDefaultAsync(x => x.Name == showroomName) : showrooms.FirstOrDefault());
        ViewBag.PreviewShowroomAddressBlock = snapshot?.ShowroomAddressBlock;
        ViewBag.PreviewPreparedByName = snapshot?.PreparedByName ?? (authorizedLetter ? null :
            LetterheadPlaceholderLayout.PersonName(await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == CurrentUserId())));
        ViewBag.PreviewApprovedByName = snapshot?.ApprovedByName;
        ViewBag.PreviewCompanyName = snapshot?.CompanyName ??
            (string.IsNullOrWhiteSpace(head?.Name) ? (configuration["LETTERVAULT_COMPANY_NAME"] ?? "Jayalakshmi Silks Pvt Ltd") : head.Name);
        ViewBag.PreviewFooterLocations = snapshot?.FooterLocations ?? head?.FooterLocations ?? "";
        ViewBag.PreviewCompanyGSTIN = snapshot?.CompanyGSTIN ?? head?.CompanyGSTIN ?? "";
        ViewBag.PreviewCompanyCIN = snapshot?.CompanyCIN ?? head?.CompanyCIN ?? "";
        var artworkRoot = configuration["LETTERVAULT_BRANDING_PATH"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "branding");
        var artworkPath = snapshot is null ? head?.TemplateArtworkPath : snapshot.TemplateArtworkPath;
        ViewBag.PreviewHasArtwork = !string.IsNullOrWhiteSpace(artworkPath) &&
            System.IO.File.Exists(Path.Combine(artworkRoot, artworkPath));
        ViewBag.PreviewArtworkUrl = Url.Action("LetterheadArtwork", "Admin",
            new { asset = snapshot is null ? null : snapshot.TemplateArtworkPath, v = DateTimeOffset.UtcNow.ToUnixTimeSeconds() });
        ViewBag.HeaderDetailsLeftPercent = snapshot?.HeaderDetailsLeftPercent ?? head?.HeaderDetailsLeftPercent ?? 66;
        ViewBag.HeaderDetailsTopPercent = snapshot?.HeaderDetailsTopPercent ?? head?.HeaderDetailsTopPercent ?? 2.2;
        ViewBag.HeaderDetailsWidthPercent = snapshot?.HeaderDetailsWidthPercent ?? head?.HeaderDetailsWidthPercent ?? 29;
        ViewBag.HeaderDetailsHeightPercent = snapshot?.HeaderDetailsHeightPercent ?? head?.HeaderDetailsHeightPercent ?? 9.5;
        ViewBag.HeaderDetailsFontSizePt = snapshot?.HeaderDetailsFontSizePt ?? head?.HeaderDetailsFontSizePt ?? 7.2;
        ViewBag.HeaderDetailsColor = snapshot?.HeaderDetailsColor ?? head?.HeaderDetailsColor ?? "#FFFFFF";
        ViewBag.HeaderDetailsAlignment = snapshot?.HeaderDetailsAlignment ?? head?.HeaderDetailsAlignment ?? "right";
        var layoutJson = snapshot is null
            ? LetterheadPlaceholderLayout.NormalizeJson(head?.PlaceholderLayoutJson)
            : LetterheadPlaceholderLayout.NormalizeSnapshotJson(snapshot.PlaceholderLayoutJson);
        LetterheadPlaceholderLayout layout;
        try { layout = System.Text.Json.JsonSerializer.Deserialize<LetterheadPlaceholderLayout>(layoutJson) ?? LetterheadPlaceholderLayout.Default; }
        catch (System.Text.Json.JsonException) { layout = LetterheadPlaceholderLayout.Default; }
        var configuredBodyTop = snapshot?.BodyTopMarginMm ?? head?.BodyTopMarginMm ?? 43;
        ViewBag.BodyTopMarginMm = layout.ResolveContentStartMm(configuredBodyTop);
        ViewBag.ContinuationBodyTopMarginMm = layout.ResolveContinuationStartMm(configuredBodyTop);
        ViewBag.HasFlowLayout = layout.SchemaVersion >= 2;
        ViewBag.BodyBottomMarginMm = layout.ResolveContentBottomMm(snapshot?.BodyBottomMarginMm ?? head?.BodyBottomMarginMm ?? 27);
        ViewBag.PreviewPlaceholderLayoutJson = layoutJson;
    }
    private async Task<byte[]> GetIssuedPdfAsync(Letter letter)
    {
        var directory = Path.GetFullPath(configuration["LETTERVAULT_STORAGE_PATH"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "letters"));
        if (!string.IsNullOrWhiteSpace(letter.PdfFilePath))
        {
            var storedPath = Path.GetFullPath(letter.PdfFilePath);
            if (storedPath.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.Ordinal) && System.IO.File.Exists(storedPath))
                return await System.IO.File.ReadAllBytesAsync(storedPath);
        }

        // Older issued records without a stored PDF are rendered once using the
        // currently approved master, then pinned for subsequent print/download.
        var bytes = await pdf.GenerateAsync(letter);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"letter-{letter.Id}.pdf");
        await System.IO.File.WriteAllBytesAsync(path, bytes);
        letter.PdfFilePath = path;
        await db.SaveChangesAsync();
        return bytes;
    }

    private async Task<byte[]> StorePdfAsync(Letter letter)
    {
        var bytes = await pdf.GenerateAsync(letter);
        var directory = configuration["LETTERVAULT_STORAGE_PATH"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "letters");
        Directory.CreateDirectory(directory);
        await System.IO.File.WriteAllBytesAsync(Path.Combine(directory, $"letter-{letter.Id}.pdf"), bytes);
        letter.PdfFilePath = Path.Combine(directory, $"letter-{letter.Id}.pdf");
        await db.SaveChangesAsync();
        return bytes;
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool CanEdit(Letter letter) =>
        letter.CreatedById == CurrentUserId() && (letter.Status is "Draft" or "Rejected");
}