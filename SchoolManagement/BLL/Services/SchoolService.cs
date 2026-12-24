using System.ComponentModel.DataAnnotations;
using DAL;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public enum Result { Ok, NotFound, Invalid, Conflict }
public record ClassDto([Required, StringLength(50)] string Name, int? TeacherId);
public record ParentDto([Required] string FullName, [Required, Phone] string Phone,
    [EmailAddress] string? Email);
public record StudentDto([Required, StringLength(100)] string FullName, DateOnly DateOfBirth,
    int ClassRoomId, int ParentId, string? HealthNote, string? DietNote, int Version);

public class SchoolService(AppDbContext db, ICurrentUser current)
{
    // Admin xem tất cả; giáo viên xem lớp mình; phụ huynh xem con mình
    private IQueryable<Student> Visible(bool isAdmin) => isAdmin
        ? db.Students
        : db.Students.Where(s => s.ClassRoom!.Teacher!.UserId == current.Id
                              || s.Parent!.UserId == current.Id);

    private static IQueryable<object> Map(IQueryable<Student> q) => q.Select(s => new
    {
        s.Id,
        s.FullName,
        s.DateOfBirth,
        s.ClassRoomId,
        ClassName = s.ClassRoom!.Name,
        s.ParentId,
        ParentName = s.Parent!.FullName,
        s.HealthNote,
        s.DietNote,
        s.Version
    });

    public async Task<object> GetStudentsAsync(bool isAdmin, string? search, int? classId,
        string? sort, bool desc, int page, int size)
    {
        page = Math.Max(page, 1);
        size = Math.Clamp(size, 1, 100);
        var q = Visible(isAdmin).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(s => s.FullName.Contains(search));
        if (classId != null) q = q.Where(s => s.ClassRoomId == classId);

        var ordered = (sort, desc) switch
        {
            ("dob", false) => q.OrderBy(s => s.DateOfBirth),
            ("dob", true) => q.OrderByDescending(s => s.DateOfBirth),
            (_, true) => q.OrderByDescending(s => s.FullName),
            _ => q.OrderBy(s => s.FullName)
        };
        var total = await q.CountAsync();
        var items = await Map(ordered.ThenBy(s => s.Id).Skip((page - 1) * size).Take(size))
            .ToListAsync();
        return new { total, items };
    }

    public Task<object?> GetStudentAsync(bool isAdmin, int id) =>
        Map(Visible(isAdmin).Where(s => s.Id == id)).FirstOrDefaultAsync();

    private async Task<bool> ValidAsync(StudentDto d) =>
        d.DateOfBirth < DateOnly.FromDateTime(DateTime.Today)
        && await db.Classes.AnyAsync(c => c.Id == d.ClassRoomId)
        && await db.Parents.AnyAsync(p => p.Id == d.ParentId);

    private static void Copy(StudentDto d, Student s)
    {
        s.FullName = d.FullName.Trim();
        s.DateOfBirth = d.DateOfBirth;
        s.ClassRoomId = d.ClassRoomId;
        s.ParentId = d.ParentId;
        s.HealthNote = d.HealthNote;
        s.DietNote = d.DietNote;
    }

    public async Task<(Result, int)> CreateStudentAsync(StudentDto d)
    {
        if (!await ValidAsync(d)) return (Result.Invalid, 0);
        var s = new Student();
        Copy(d, s);
        db.Students.Add(s);
        await db.SaveChangesAsync();
        return (Result.Ok, s.Id);
    }

    public async Task<Result> UpdateStudentAsync(int id, StudentDto d)
    {
        var s = await db.Students.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return Result.NotFound;
        if (s.Version != d.Version) return Result.Conflict;
        if (!await ValidAsync(d)) return Result.Invalid;
        Copy(d, s);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Result.Conflict; }
        return Result.Ok;
    }

    public async Task<Result> DeleteStudentAsync(int id)
    {
        var s = await db.Students.FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return Result.NotFound;
        db.Students.Remove(s);              // xóa mềm
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task<object> GetClassesAsync(bool isAdmin, string? search, int page, int size)
    {
        page = Math.Max(page, 1);
        size = Math.Clamp(size, 1, 100);
        var q = db.Classes.AsNoTracking();
        if (!isAdmin) q = q.Where(c => c.Teacher!.UserId == current.Id);
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(c => c.Name.Contains(search));
        var total = await q.CountAsync();
        var items = await q.OrderBy(c => c.Name).Skip((page - 1) * size).Take(size)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.TeacherId,
                StudentCount = db.Students.Count(s => s.ClassRoomId == c.Id)
            }).ToListAsync();
        return new { total, items };
    }

    public async Task<(Result, int)> SaveClassAsync(int? id, ClassDto d)
    {
        var name = d.Name.Trim();
        var c = id == null ? new ClassRoom() : await db.Classes.FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return (Result.NotFound, 0);
        if (await db.Classes.AnyAsync(x => x.Name == name && x.Id != c.Id)) return (Result.Conflict, 0);
        if (d.TeacherId != null && !await db.Teachers.AnyAsync(t => t.Id == d.TeacherId))
            return (Result.Invalid, 0);
        c.Name = name;
        c.TeacherId = d.TeacherId;
        if (id == null) db.Classes.Add(c);
        await db.SaveChangesAsync();
        return (Result.Ok, c.Id);
    }

    public async Task<Result> DeleteClassAsync(int id)
    {
        var c = await db.Classes.FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return Result.NotFound;
        if (await db.Students.AnyAsync(s => s.ClassRoomId == id)) return Result.Conflict;
        db.Classes.Remove(c);
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task<int> CreateParentAsync(ParentDto d)
    {
        var p = new Parent { FullName = d.FullName, Phone = d.Phone, Email = d.Email };
        db.Parents.Add(p);
        await db.SaveChangesAsync();
        return p.Id;
    }
}