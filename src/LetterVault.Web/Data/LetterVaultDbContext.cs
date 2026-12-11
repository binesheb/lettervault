using LetterVault.Web.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
namespace LetterVault.Web.Data;
public sealed class LetterVaultDbContext(DbContextOptions<LetterVaultDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<LetterHead> LetterHeads => Set<LetterHead>();
    public DbSet<LetterCounter> LetterCounters => Set<LetterCounter>();
    public DbSet<Letter> Letters => Set<Letter>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Department>().HasIndex(x => x.Name).IsUnique();
        b.Entity<LetterCounter>().HasIndex(x => x.Year).IsUnique();
        b.Entity<Letter>().HasIndex(x => x.ReferenceNo).IsUnique();
        b.Entity<Letter>().HasIndex(x => x.LetterDate);
        b.Entity<Letter>().HasIndex(x => x.Subject);
        b.Entity<Letter>().HasIndex(x => new { x.DepartmentId, x.CreatedUtc });
        b.Entity<Letter>().HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().Property(x => x.ContentHtml).HasColumnType("nvarchar(max)");
        b.Entity<AuditLog>().HasIndex(x => new { x.Module, x.RecordId, x.PerformedUtc });
    }
}
