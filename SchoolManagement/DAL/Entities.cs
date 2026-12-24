using Microsoft.AspNetCore.Identity;

namespace DAL;

public class AppUser : IdentityUser { public string FullName { get; set; } = ""; }

public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }

    [System.ComponentModel.DataAnnotations.ConcurrencyCheck]
    public int Version { get; set; } = 1;
}

public class Teacher : BaseEntity
{
    public string FullName { get; set; } = "";
    public string? UserId { get; set; }
}

public class Parent : BaseEntity
{
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? UserId { get; set; }
}

public class ClassRoom : BaseEntity
{
    public string Name { get; set; } = "";
    public int? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
}

public class Student : BaseEntity
{
    public string FullName { get; set; } = "";
    public DateOnly DateOfBirth { get; set; }
    public int ClassRoomId { get; set; }
    public ClassRoom? ClassRoom { get; set; }
    public int ParentId { get; set; }
    public Parent? Parent { get; set; }
    public string? HealthNote { get; set; }
    public string? DietNote { get; set; }
}

public enum AttendanceStatus { Present, Absent, Excused }
public class Attendance : BaseEntity
{
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public DateOnly Date { get; set; }
    public AttendanceStatus Status { get; set; }
    public string? Note { get; set; }
}

public enum LeaveStatus { Pending, Approved, Rejected }
public class LeaveRequest : BaseEntity
{
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public string Reason { get; set; } = "";
    public LeaveStatus Status { get; set; }
    public string? RejectReason { get; set; }
}

public class Report : BaseEntity
{
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public string SchoolYear { get; set; } = "";
    public string Term { get; set; } = "";
    public string Subject { get; set; } = "";
    public decimal? Score { get; set; }
    public string? Comment { get; set; }
}

public class Message : BaseEntity
{
    public string SenderId { get; set; } = "";
    public string ReceiverId { get; set; } = "";
    public string Content { get; set; } = "";
    public bool IsRead { get; set; }
}

public class Notification : BaseEntity
{
    public string UserId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public bool IsRead { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }
    public string? UserId { get; set; }
    public string Action { get; set; } = "";
    public string TableName { get; set; } = "";
    public string? RecordId { get; set; }
    public string? Changes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}