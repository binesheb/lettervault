using LetterVault.Models;
using Microsoft.EntityFrameworkCore;

namespace LetterVault.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Letter> Letters => Set<Letter>();
    public DbSet<LetterCounter> Counters => Set<LetterCounter>();
    public DbSet<LetterReferenceCounter> LetterReferenceCounters => Set<LetterReferenceCounter>();
    public DbSet<LetterHead> LetterHeads => Set<LetterHead>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Showroom> Showrooms => Set<Showroom>();
    public DbSet<AppRole> Roles => Set<AppRole>();
    public DbSet<UserDepartment> UserDepartments => Set<UserDepartment>();
    public DbSet<UserShowroom> UserShowrooms => Set<UserShowroom>();
    public DbSet<SetupState> SetupStates => Set<SetupState>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<SetupState>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<AppUser>().HasIndex(x => x.Username).IsUnique();
        b.Entity<AppUser>().HasIndex(x => x.ReportingManagerId);
        b.Entity<AppUser>().HasOne(x => x.ReportingManager).WithMany(x => x.DirectReports)
            .HasForeignKey(x => x.ReportingManagerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<AppUser>().Property(x => x.DisplayName).HasMaxLength(150);
        b.Entity<AppUser>().HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<AppUser>().HasOne(x => x.Showroom).WithMany().HasForeignKey(x => x.ShowroomId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<UserDepartment>().HasKey(x => new { x.UserId, x.DepartmentId });
        b.Entity<UserDepartment>().HasOne(x => x.User).WithMany(x => x.DepartmentAssignments).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<UserDepartment>().HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<UserShowroom>().HasKey(x => new { x.UserId, x.ShowroomId });
        b.Entity<UserShowroom>().HasOne(x => x.User).WithMany(x => x.ShowroomAssignments).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<UserShowroom>().HasOne(x => x.Showroom).WithMany().HasForeignKey(x => x.ShowroomId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Department>().Property(x => x.Name).HasMaxLength(100);
        b.Entity<Department>().Property(x => x.ShortCode).HasMaxLength(12);
        b.Entity<Department>().HasIndex(x => x.ShortCode).IsUnique().HasFilter("\"ShortCode\" IS NOT NULL");
        b.Entity<Department>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Showroom>().Property(x => x.Name).HasMaxLength(150);
        b.Entity<Showroom>().Property(x => x.ShortCode).HasMaxLength(12);
        b.Entity<Showroom>().HasIndex(x => x.ShortCode).IsUnique().HasFilter("\"ShortCode\" IS NOT NULL");
        b.Entity<Showroom>().Property(x => x.Location).HasMaxLength(200);
        b.Entity<Showroom>().Property(x => x.Address).HasMaxLength(500);
        b.Entity<Showroom>().Property(x => x.AddressLine2).HasMaxLength(500);
        b.Entity<Showroom>().Property(x => x.PinCode).HasMaxLength(6);
        b.Entity<Showroom>().Property(x => x.Website).HasMaxLength(254);
        b.Entity<Showroom>().Property(x => x.State).HasMaxLength(100);
        b.Entity<Showroom>().Property(x => x.GSTIN).HasMaxLength(15);
        b.Entity<Showroom>().Property(x => x.Phone).HasMaxLength(30);
        b.Entity<Showroom>().Property(x => x.Email).HasMaxLength(254);
        b.Entity<Showroom>().HasIndex(x => x.Name).IsUnique();
        b.Entity<AppRole>().Property(x => x.Name).HasMaxLength(80);
        b.Entity<AppRole>().Property(x => x.PermissionProfile).HasMaxLength(30);
        b.Entity<AppRole>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Letter>().Property(x => x.ReferenceNo).HasMaxLength(450);
        b.Entity<Letter>().Property(x => x.Status).HasMaxLength(30);
        b.Entity<Letter>().Property(x => x.LetterDate).HasColumnType("timestamp without time zone");
        b.Entity<AppUser>().ToTable(t => t.HasCheckConstraint("CK_Users_NoSelfReporting", "\"ReportingManagerId\" IS NULL OR \"ReportingManagerId\" <> \"Id\""));
        b.Entity<Letter>().HasIndex(x => x.ReferenceNo).IsUnique().HasFilter("\"ReferenceNo\" IS NOT NULL");
        b.Entity<Letter>().HasIndex(x => new { x.ApproverUserId, x.Status, x.SubmittedDate });
        b.Entity<Letter>().ToTable(t => t.HasCheckConstraint("CK_Letters_ReferenceMatchesWorkflowStatus",
            "(\"Status\" IN ('Draft', 'Pending Approval', 'Rejected') AND \"ReferenceNo\" IS NULL) OR (\"Status\" IN ('Approved', 'Archived') AND \"ReferenceNo\" IS NOT NULL)"));
        b.Entity<Letter>().HasOne(x => x.ApproverUser).WithMany().HasForeignKey(x => x.ApproverUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.DecisionById).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasIndex(x => new { x.LetterDate, x.Department, x.Showroom });
        b.Entity<Letter>().HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Letter>().HasOne(x => x.ModifiedBy).WithMany().HasForeignKey(x => x.ModifiedById).OnDelete(DeleteBehavior.Restrict);
        b.Entity<LetterCounter>().HasKey(x => x.Year);
        b.Entity<LetterCounter>().Property(x => x.Year).ValueGeneratedNever();
        b.Entity<LetterReferenceCounter>().HasKey(x => new { x.ScopeKey, x.FinancialYearStart });
        b.Entity<LetterReferenceCounter>().Property(x => x.ScopeKey).HasMaxLength(300);
        b.Entity<LetterReferenceCounter>().Property(x => x.FinancialYearStart).ValueGeneratedNever();
        b.Entity<AuditLog>().HasIndex(x => x.PerformedDate);
    }
}
