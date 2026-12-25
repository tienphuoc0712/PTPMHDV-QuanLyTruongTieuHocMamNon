using System.ComponentModel.DataAnnotations;
using DAL;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public record MarkDto(int StudentId, AttendanceStatus Status, string? Note);
public record AttendanceDto(int ClassId, DateOnly Date, List<MarkDto> Items);
public record LeaveDto(int StudentId, DateOnly FromDate, DateOnly ToDate,
    [Required, StringLength(500)] string Reason);
public record RejectDto([Required, StringLength(500)] string Reason);

public class AttendanceService(AppDbContext db, ICurrentUser current)
{
    private Task<bool> CanTeachAsync(bool isAdmin, int classId) => db.Classes.AnyAsync(c =>
        c.Id == classId && (isAdmin || c.Teacher!.UserId == current.Id));

    public async Task<object?> SheetAsync(bool isAdmin, int classId, DateOnly date)
    {
        if (!await CanTeachAsync(isAdmin, classId)) return null;
        var students = await db.Students.Where(s => s.ClassRoomId == classId)
            .OrderBy(s => s.FullName).Select(s => new { s.Id, s.FullName }).ToListAsync();
        var marks = await db.Attendances.AsNoTracking()
            .Where(a => a.Date == date && a.Student!.ClassRoomId == classId)
            .ToDictionaryAsync(a => a.StudentId);
        var onLeave = await db.LeaveRequests
            .Where(l => l.Status == LeaveStatus.Approved && l.FromDate <= date && l.ToDate >= date)
            .Select(l => l.StudentId).ToListAsync();

        return students.Select(s =>
        {
            marks.TryGetValue(s.Id, out var m);
            var fallback = onLeave.Contains(s.Id) ? AttendanceStatus.Excused : AttendanceStatus.Present;
            return new
            {
                StudentId = s.Id,
                s.FullName,
                Status = m?.Status ?? fallback,
                m?.Note,
                Saved = m != null
            };
        }).ToList();
    }

    public async Task<Result> SaveAsync(bool isAdmin, AttendanceDto d)
    {
        if (!await CanTeachAsync(isAdmin, d.ClassId)) return Result.NotFound;
        if (d.Date > DateOnly.FromDateTime(DateTime.Today) || d.Items == null) return Result.Invalid;
        var ids = await db.Students.Where(s => s.ClassRoomId == d.ClassId)
            .Select(s => s.Id).ToListAsync();
        if (d.Items.Any(i => !ids.Contains(i.StudentId) || !Enum.IsDefined(i.Status))
            || d.Items.Select(i => i.StudentId).Distinct().Count() != d.Items.Count)
            return Result.Invalid;

        var marks = await db.Attendances.Where(a => a.Date == d.Date && ids.Contains(a.StudentId))
            .ToDictionaryAsync(a => a.StudentId);
        foreach (var i in d.Items)
        {
            if (!marks.TryGetValue(i.StudentId, out var a))
                db.Attendances.Add(a = new Attendance { StudentId = i.StudentId, Date = d.Date });
            a.Status = i.Status;
            a.Note = i.Note;
        }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Result.Conflict; }
        return Result.Ok;
    }

    private IQueryable<Student> Visible(bool isAdmin) => db.Students.Where(s => isAdmin
        || s.ClassRoom!.Teacher!.UserId == current.Id || s.Parent!.UserId == current.Id);

    public async Task<object?> HistoryAsync(bool isAdmin, int studentId)
    {
        if (!await Visible(isAdmin).AnyAsync(s => s.Id == studentId)) return null;
        return await db.Attendances.Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.Date).Take(60)
            .Select(a => new { a.Date, a.Status, a.Note }).ToListAsync();
    }

    public async Task<object> LeavesAsync(bool isAdmin) => await db.LeaveRequests
        .Where(l => isAdmin || l.Student!.ClassRoom!.Teacher!.UserId == current.Id
                            || l.Student!.Parent!.UserId == current.Id)
        .OrderByDescending(l => l.Id).Take(100)
        .Select(l => new
        {
            l.Id,
            StudentName = l.Student!.FullName,
            l.FromDate,
            l.ToDate,
            l.Reason,
            l.Status,
            l.RejectReason
        }).ToListAsync();

    public async Task<Result> CreateLeaveAsync(bool isAdmin, LeaveDto d)
    {
        if (!await Visible(isAdmin).AnyAsync(s => s.Id == d.StudentId)) return Result.NotFound;
        if (d.FromDate.Year < 2000 || d.ToDate < d.FromDate
            || d.ToDate.DayNumber - d.FromDate.DayNumber > 30) return Result.Invalid;
        if (await db.LeaveRequests.AnyAsync(l => l.StudentId == d.StudentId
            && l.Status != LeaveStatus.Rejected
            && l.FromDate <= d.ToDate && l.ToDate >= d.FromDate)) return Result.Conflict;
        db.LeaveRequests.Add(new LeaveRequest
        {
            StudentId = d.StudentId,
            FromDate = d.FromDate,
            ToDate = d.ToDate,
            Reason = d.Reason.Trim()
        });
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task<Result> DecideAsync(bool isAdmin, int id, string? rejectReason)
    {
        var l = await db.LeaveRequests.Include(x => x.Student!).ThenInclude(s => s.Parent)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (l == null || !await CanTeachAsync(isAdmin, l.Student!.ClassRoomId)) return Result.NotFound;
        if (l.Status != LeaveStatus.Pending) return Result.Conflict;

        var approved = rejectReason == null;
        l.Status = approved ? LeaveStatus.Approved : LeaveStatus.Rejected;
        l.RejectReason = rejectReason;

        if (approved)
        {
            var marks = await db.Attendances.Where(a => a.StudentId == l.StudentId
                && a.Date >= l.FromDate && a.Date <= l.ToDate).ToDictionaryAsync(a => a.Date);
            for (var day = l.FromDate; day <= l.ToDate; day = day.AddDays(1))
            {
                if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
                if (!marks.TryGetValue(day, out var a))
                    db.Attendances.Add(a = new Attendance { StudentId = l.StudentId, Date = day });
                a.Status = AttendanceStatus.Excused;
                a.Note = "Nghỉ phép";
            }
        }

        var userId = l.Student.Parent?.UserId;
        if (userId != null)
            db.Notifications.Add(new Notification
            {
                UserId = userId,
                Title = "Đơn xin nghỉ",
                Content = approved ? "Đơn đã được duyệt" : "Đơn bị từ chối: " + rejectReason
            });
        await db.SaveChangesAsync();
        return Result.Ok;
    }
}