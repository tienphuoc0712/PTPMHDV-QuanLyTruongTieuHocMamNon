using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace DAL;

public class AppDbContext : IdentityDbContext<AppUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Parent> Parents => Set<Parent>();
    public DbSet<ClassRoom> Classes => Set<ClassRoom>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Teacher>().HasQueryFilter(x => !x.IsDeleted);
        b.Entity<Parent>().HasQueryFilter(x => !x.IsDeleted);
        b.Entity<ClassRoom>().HasQueryFilter(x => !x.IsDeleted);
        b.Entity<Student>().HasQueryFilter(x => !x.IsDeleted);
        b.Entity<Attendance>().HasQueryFilter(x => !x.IsDeleted);
        b.Entity<LeaveRequest>().HasQueryFilter(x => !x.IsDeleted);
        b.Entity<Report>().HasQueryFilter(x => !x.IsDeleted);
        b.Entity<Message>().HasQueryFilter(x => !x.IsDeleted);
        b.Entity<Notification>().HasQueryFilter(x => !x.IsDeleted);

        b.Entity<Attendance>().HasIndex(x => new { x.StudentId, x.Date })
            .IsUnique().HasFilter("[IsDeleted] = 0");

        b.Entity<Report>(e =>
        {
            e.Property(x => x.SchoolYear).HasMaxLength(20);
            e.Property(x => x.Term).HasMaxLength(20);
            e.Property(x => x.Subject).HasMaxLength(100);
            e.Property(x => x.Score).HasPrecision(4, 2);
            e.HasIndex(x => new { x.StudentId, x.SchoolYear, x.Term, x.Subject })
                .IsUnique().HasFilter("[IsDeleted] = 0");
        });

        b.Entity<Teacher>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<Parent>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<Teacher>().HasIndex(x => x.UserId)
            .IsUnique().HasFilter("[UserId] IS NOT NULL AND [IsDeleted] = 0");
        b.Entity<Parent>().HasIndex(x => x.UserId)
            .IsUnique().HasFilter("[UserId] IS NOT NULL AND [IsDeleted] = 0");

        b.Entity<Message>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.SenderId);
        b.Entity<Message>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReceiverId);
        b.Entity<Notification>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);

        foreach (var fk in b.Model.GetEntityTypes()
                     .Where(e => typeof(BaseEntity).IsAssignableFrom(e.ClrType))
                     .SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}