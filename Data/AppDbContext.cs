using LetterVault.Models;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Letter> Letters => Set<Letter>();
    public DbSet<LetterCounter> Counters => Set<LetterCounter>();
    public DbSet<LetterHead> LetterHeads => Set<LetterHead>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AppUser>().HasIndex(x => x.Username).IsUnique();
        b.Entity<Letter>().HasIndex(x => x.ReferenceNo).IsUnique();
        b.Entity<Letter>().HasIndex(x => new { x.LetterDate, x.Department });
        b.Entity<Letter>().HasOne(x => x.CreatedBy).WithMany()
            .HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasOne(x => x.ModifiedBy).WithMany()
            .HasForeignKey(x => x.ModifiedById).OnDelete(DeleteBehavior.Restrict);

        // The calendar year is the natural key, not a SQL Server-generated identity.
        b.Entity<LetterCounter>().HasKey(x => x.Year);
        b.Entity<LetterCounter>().Property(x => x.Year).ValueGeneratedNever();

        b.Entity<AuditLog>().HasIndex(x => x.PerformedDate);
    }
}
