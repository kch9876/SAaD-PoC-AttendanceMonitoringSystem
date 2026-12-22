using AttendanceMonitoringSystem.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AttendanceMonitoringSystem.Adapters.Persistence;

public class AttendanceDbContext : DbContext
{
    public AttendanceDbContext(DbContextOptions<AttendanceDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<ModuleOccurrence> ModuleOccurrences => Set<ModuleOccurrence>();
    public DbSet<Enrolment> Enrolments => Set<Enrolment>();
    public DbSet<TeachingSession> TeachingSessions => Set<TeachingSession>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<AttendanceAuditLog> AttendanceAuditLogs => Set<AttendanceAuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Name).HasMaxLength(120).IsRequired();
            e.Property(u => u.Email).HasMaxLength(160).IsRequired();
        });

        modelBuilder.Entity<UserRole>(e =>
        {
            e.HasIndex(r => new { r.UserId, r.RoleName }).IsUnique();
            e.HasOne(r => r.User)
                .WithMany(u => u.Roles)
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ModuleOccurrence>(e =>
        {
            e.HasIndex(m => new { m.ModuleCode, m.AcademicYear }).IsUnique();
            e.HasOne(m => m.ModuleLeader)
                .WithMany()
                .HasForeignKey(m => m.ModuleLeaderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Enrolment>(e =>
        {
            e.HasIndex(x => new { x.ModuleOccurrenceId, x.StudentId }).IsUnique();
            e.HasOne(x => x.ModuleOccurrence)
                .WithMany(m => m.Enrolments)
                .HasForeignKey(x => x.ModuleOccurrenceId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeachingSession>(e =>
        {
            e.HasIndex(s => s.CheckInPin);
            e.HasOne(s => s.ModuleOccurrence)
                .WithMany(m => m.TeachingSessions)
                .HasForeignKey(s => s.ModuleOccurrenceId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Tutor)
                .WithMany()
                .HasForeignKey(s => s.TutorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttendanceRecord>(e =>
        {
            e.HasIndex(r => new { r.SessionId, r.StudentId }).IsUnique();
            e.HasOne(r => r.Session)
                .WithMany(s => s.AttendanceRecords)
                .HasForeignKey(r => r.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Student)
                .WithMany()
                .HasForeignKey(r => r.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttendanceAuditLog>(e =>
        {
            e.HasOne(a => a.AttendanceRecord)
                .WithMany(r => r.AuditLogs)
                .HasForeignKey(a => a.AttendanceRecordId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.ActorUser)
                .WithMany()
                .HasForeignKey(a => a.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
