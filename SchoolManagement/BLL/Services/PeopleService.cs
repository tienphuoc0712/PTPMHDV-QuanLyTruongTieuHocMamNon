using System.ComponentModel.DataAnnotations;
using DAL;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public record PersonDto([Required, StringLength(100)] string FullName, string? Phone,
    [EmailAddress] string? Email, string? UserId);

public class PeopleService(AppDbContext db, UserManager<AppUser> users)
{
    public async Task<object> TeachersAsync(string? search, int page, int size)
    {
        page = Math.Max(page, 1);
        size = Math.Clamp(size, 1, 100);
        var q = db.Teachers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) q = q.Where(t => t.FullName.Contains(search));
        var total = await q.CountAsync();
        var items = await q.OrderBy(t => t.FullName).ThenBy(t => t.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(t => new { t.Id, t.FullName, t.UserId }).ToListAsync();
        return new { total, items };
    }

    public async Task<object> ParentsAsync(string? search, int page, int size)
    {
        page = Math.Max(page, 1);
        size = Math.Clamp(size, 1, 100);
        var q = db.Parents.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(p => p.FullName.Contains(search) || p.Phone.Contains(search));
        var total = await q.CountAsync();
        var items = await q.OrderBy(p => p.FullName).ThenBy(p => p.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(p => new { p.Id, p.FullName, p.Phone, p.Email, p.UserId }).ToListAsync();
        return new { total, items };
    }

    public async Task<object> AccountsAsync(string role) =>
        (await users.GetUsersInRoleAsync(role == "Teacher" ? "Teacher" : "Parent"))
            .Select(u => new { u.Id, u.FullName, u.Email }).ToList();

    private async Task<bool> RoleOkAsync(string? userId, string role)
    {
        if (string.IsNullOrEmpty(userId)) return true;
        var user = await users.FindByIdAsync(userId);
        return user != null && await users.IsInRoleAsync(user, role);
    }

    public async Task<Result> SaveTeacherAsync(int? id, PersonDto d)
    {
        var t = id == null ? new Teacher() : await db.Teachers.FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return Result.NotFound;
        if (!await RoleOkAsync(d.UserId, "Teacher")) return Result.Invalid;
        var userId = string.IsNullOrEmpty(d.UserId) ? null : d.UserId;
        if (userId != null && await db.Teachers.AnyAsync(x => x.UserId == userId && x.Id != t.Id))
            return Result.Conflict;
        t.FullName = d.FullName.Trim();
        t.UserId = userId;
        if (id == null) db.Teachers.Add(t);
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task<Result> UpdateParentAsync(int id, PersonDto d)
    {
        var p = await db.Parents.FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return Result.NotFound;
        if (string.IsNullOrWhiteSpace(d.Phone) || !await RoleOkAsync(d.UserId, "Parent"))
            return Result.Invalid;
        var userId = string.IsNullOrEmpty(d.UserId) ? null : d.UserId;
        if (userId != null && await db.Parents.AnyAsync(x => x.UserId == userId && x.Id != id))
            return Result.Conflict;
        p.FullName = d.FullName.Trim();
        p.Phone = d.Phone.Trim();
        p.Email = d.Email;
        p.UserId = userId;
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task<Result> DeleteTeacherAsync(int id)
    {
        var t = await db.Teachers.FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return Result.NotFound;
        if (await db.Classes.AnyAsync(c => c.TeacherId == id)) return Result.Conflict;
        db.Teachers.Remove(t);
        await db.SaveChangesAsync();
        return Result.Ok;
    }

    public async Task<Result> DeleteParentAsync(int id)
    {
        var p = await db.Parents.FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return Result.NotFound;
        if (await db.Students.AnyAsync(s => s.ParentId == id)) return Result.Conflict;
        db.Parents.Remove(p);
        await db.SaveChangesAsync();
        return Result.Ok;
    }
}