using DAL;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public class StatisticService(AppDbContext db, ICurrentUser current)
{
    private IQueryable<ClassRoom> Classes(bool isAdmin) =>
        db.Classes.Where(c => isAdmin || c.Teacher!.UserId == current.Id);

    public async Task<object> DashboardAsync(bool isAdmin)
    {
        var ids = await Classes(isAdmin).Select(c => c.Id).ToListAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var marks = await db.Attendances
            .Where(a => a.Date == today && ids.Contains(a.Student!.ClassRoomId))
            .Select(a => a.Status).ToListAsync();

        return new
        {
            Students = await db.Students.CountAsync(s => ids.Contains(s.ClassRoomId)),
            Classes = ids.Count,
            Teachers = isAdmin ? await db.Teachers.CountAsync() : (int?)null,
            Present = marks.Count(x => x == AttendanceStatus.Present),
            Absent = marks.Count(x => x == AttendanceStatus.Absent),
            Excused = marks.Count(x => x == AttendanceStatus.Excused),
            PendingLeaves = await db.LeaveRequests.CountAsync(l =>
                l.Status == LeaveStatus.Pending && ids.Contains(l.Student!.ClassRoomId))
        };
    }

    public async Task<object?> AttendanceAsync(bool isAdmin, int classId, DateOnly from, DateOnly to)
    {
        if (!await Classes(isAdmin).AnyAsync(c => c.Id == classId)) return null;
        var students = await db.Students.Where(s => s.ClassRoomId == classId)
            .OrderBy(s => s.FullName).Select(s => new { s.Id, s.FullName }).ToListAsync();
        var marks = await db.Attendances.AsNoTracking()
            .Where(a => a.Date >= from && a.Date <= to && a.Student!.ClassRoomId == classId)
            .ToListAsync();
        var byStudent = marks.ToLookup(a => a.StudentId);

        return students.Select(s =>
        {
            var list = byStudent[s.Id].ToList();
            var present = list.Count(a => a.Status == AttendanceStatus.Present);
            return new
            {
                s.FullName,
                Present = present,
                Absent = list.Count(a => a.Status == AttendanceStatus.Absent),
                Excused = list.Count(a => a.Status == AttendanceStatus.Excused),
                Rate = list.Count == 0 ? (double?)null : Math.Round(100.0 * present / list.Count, 1)
            };
        }).ToList();
    }

    public async Task<object?> ResultsAsync(bool isAdmin, int classId, string year, string term)
    {
        if (!await Classes(isAdmin).AnyAsync(c => c.Id == classId)) return null;
        var rows = await db.Reports
            .Where(r => r.Student!.ClassRoomId == classId && r.SchoolYear == year
                        && r.Term == term && r.Score != null)
            .Select(r => new { r.StudentId, r.Student!.FullName, r.Subject, Score = r.Score!.Value })
            .ToListAsync();

        return new
        {
            Subjects = rows.GroupBy(r => r.Subject).OrderBy(g => g.Key).Select(g => new
            {
                Subject = g.Key,
                Count = g.Count(),
                Average = Math.Round(g.Average(x => x.Score), 2),
                Min = g.Min(x => x.Score),
                Max = g.Max(x => x.Score)
            }),
            Students = rows.GroupBy(r => new { r.StudentId, r.FullName }).Select(g => new
            {
                g.Key.FullName,
                Average = Math.Round(g.Average(x => x.Score), 2)
            }).OrderByDescending(x => x.Average)
        };
    }
}