using System.Security.Claims;
using LetterVault.Web.Data;
using LetterVault.Web.Models;
using LetterVault.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Web.Controllers;
[ApiController, Authorize, Route("api")]
public sealed class LettersController(LetterVaultDbContext db, ReferenceNumberService numbering,
    LetterPdfService pdf, AuditService audit, IConfiguration config) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.Today); var month = new DateOnly(today.Year, today.Month, 1);
        var year = new DateOnly(today.Year, 1, 1); var q = db.Letters.AsNoTracking();
        return Ok(new { totalLetters = await q.CountAsync(ct), todayLetters = await q.CountAsync(x => x.LetterDate == today, ct),
            thisMonth = await q.CountAsync(x => x.LetterDate >= month, ct), thisYear = await q.CountAsync(x => x.LetterDate >= year, ct),
            recentLetters = await q.OrderByDescending(x => x.CreatedUtc).Take(20).Select(x => new { x.Id, x.ReferenceNo, x.LetterDate,
                x.Subject, department = x.Department.Name, createdBy = x.CreatedBy.FullName, x.Status }).ToListAsync(ct) });
    }
    [HttpGet("departments")]
    public async Task<IActionResult> Departments(CancellationToken ct) =>
        Ok(await db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new { x.Id, x.Name }).ToListAsync(ct));
    [HttpGet("letters")]
    public async Task<IActionResult> Search(string? referenceNo, string? subject, int? departmentId, string? creator,
        DateOnly? from, DateOnly? to, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100); var q = db.Letters.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(referenceNo)) q = q.Where(x => x.ReferenceNo.Contains(referenceNo));
        if (!string.IsNullOrWhiteSpace(subject)) q = q.Where(x => x.Subject.Contains(subject));
        if (departmentId.HasValue) q = q.Where(x => x.DepartmentId == departmentId);
        if (!string.IsNullOrWhiteSpace(creator)) q = q.Where(x => x.CreatedBy.FullName.Contains(creator));
        if (from.HasValue) q = q.Where(x => x.LetterDate >= from);
        if (to.HasValue) q = q.Where(x => x.LetterDate <= to);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedUtc).Skip((page-1)*pageSize).Take(pageSize)
            .Select(x => new { x.Id, x.ReferenceNo, x.LetterDate, x.Subject, department = x.Department.Name,
                createdBy = x.CreatedBy.FullName, x.Status, x.CreatedUtc, x.ModifiedUtc }).ToListAsync(ct);
        return Ok(new { total, page, pageSize, items });
    }
    [HttpGet("letters/{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken ct)
    {
        var x = await db.Letters.AsNoTracking().Include(x => x.Department).Include(x => x.CreatedBy).SingleOrDefaultAsync(x => x.Id == id, ct);
        return x is null ? NotFound() : Ok(new { x.Id, x.ReferenceNo, x.LetterDate, x.DepartmentId, department = x.Department.Name,
            x.Subject, x.ContentHtml, x.Status, createdBy = x.CreatedBy.FullName, x.CreatedUtc, x.ModifiedUtc });
    }
    [HttpPost("letters"), Authorize(Roles = "Administrator,User")]
    public async Task<IActionResult> Create(CreateLetterRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.ContentHtml))
            return BadRequest(new { message = "Subject and content are required." });
        if (!await db.Departments.AnyAsync(x => x.Id == request.DepartmentId && x.IsActive, ct))
            return BadRequest(new { message = "Select a valid department." });
        var reference = await numbering.AllocateAsync(ct);
        var letter = new Letter { ReferenceNo = reference, LetterDate = request.LetterDate ?? DateOnly.FromDateTime(DateTime.Today),
            DepartmentId = request.DepartmentId, Subject = request.Subject.Trim(), ContentHtml = request.ContentHtml,
            CreatedById = User.FindFirstValue(ClaimTypes.NameIdentifier)!, CreatedUtc = DateTime.UtcNow };
        db.Letters.Add(letter); await db.SaveChangesAsync(ct);
        await audit.WriteAsync(User, "Created", letter.Id.ToString(), reference, ct);
        return CreatedAtAction(nameof(Get), new { id = letter.Id }, new { letter.Id, letter.ReferenceNo });
    }
    [HttpPut("letters/{id:long}"), Authorize(Roles = "Administrator,User")]
    public async Task<IActionResult> Update(long id, UpdateLetterRequest request, CancellationToken ct)
    {
        var x = await db.Letters.SingleOrDefaultAsync(x => x.Id == id, ct); if (x is null) return NotFound();
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (!User.IsInRole(LetterRoles.Administrator) && x.CreatedById != uid) return Forbid();
        if (x.Status != "Draft") return Conflict(new { message = "Only draft letters can be edited." });
        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.ContentHtml)) return BadRequest();
        if (!await db.Departments.AnyAsync(d => d.Id == request.DepartmentId && d.IsActive, ct)) return BadRequest();
        x.DepartmentId = request.DepartmentId; x.Subject = request.Subject.Trim(); x.ContentHtml = request.ContentHtml;
        if (request.LetterDate.HasValue) x.LetterDate = request.LetterDate.Value;
        x.ModifiedById = uid; x.ModifiedUtc = DateTime.UtcNow; await db.SaveChangesAsync(ct);
        await audit.WriteAsync(User, "Updated", x.Id.ToString(), x.ReferenceNo, ct);
        return Ok(new { x.Id, x.ReferenceNo, x.ModifiedUtc });
    }
    [HttpPost("letters/{id:long}/pdf"), Authorize(Roles = "Administrator,User")]
    public async Task<IActionResult> GeneratePdf(long id, CancellationToken ct)
    {
        var x = await db.Letters.SingleOrDefaultAsync(x => x.Id == id, ct); if (x is null) return NotFound();
        if (!User.IsInRole(LetterRoles.Administrator) && x.CreatedById != User.FindFirstValue(ClaimTypes.NameIdentifier)) return Forbid();
        var head = await db.LetterHeads.AsNoTracking().FirstOrDefaultAsync(x => x.IsActive, ct);
        var bytes = await pdf.GenerateAsync(x, head, ct);
        var folder = Path.Combine(config["Storage:RootPath"] ?? Path.Combine(AppContext.BaseDirectory, "data"), x.LetterDate.Year.ToString());
        Directory.CreateDirectory(folder); var name = x.ReferenceNo.Replace('/', '-') + ".pdf"; var path = Path.Combine(folder, name);
        await System.IO.File.WriteAllBytesAsync(path, bytes, ct); x.PdfFilePath = path; x.Status = "Issued";
        await db.SaveChangesAsync(ct); await audit.WriteAsync(User, "PDF generated", x.Id.ToString(), x.ReferenceNo, ct);
        return File(bytes, "application/pdf", name);
    }
    [HttpGet("letters/{id:long}/pdf")]
    public async Task<IActionResult> DownloadPdf(long id, CancellationToken ct)
    {
        var x = await db.Letters.SingleOrDefaultAsync(x => x.Id == id, ct); if (x is null) return NotFound();
        if (string.IsNullOrWhiteSpace(x.PdfFilePath) || !System.IO.File.Exists(x.PdfFilePath)) return NotFound();
        await audit.WriteAsync(User, "PDF downloaded", x.Id.ToString(), x.ReferenceNo, ct);
        return PhysicalFile(x.PdfFilePath, "application/pdf", x.ReferenceNo.Replace('/', '-') + ".pdf");
    }
}
