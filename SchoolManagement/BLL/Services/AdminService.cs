using DAL;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public class AdminService(UserManager<AppUser> users, AppDbContext db, ICurrentUser current)
{
    private static readonly string[] Roles = ["Admin", "Teacher", "Parent"];

    public async Task<object> GetUsersAsync(string? search, int page, int size)
    {
        page = Math.Max(page, 1);
        size = Math.Clamp(size, 1, 100);
        var q = users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(u => u.FullName.Contains(search) || u.Email!.Contains(search));
        return new
        {
            total = await q.CountAsync(),
            items = await q.OrderBy(u => u.Email).Skip((page - 1) * size).Take(size)
                .Select(u => new { u.Id, u.FullName, u.Email }).ToListAsync()
        };
    }

    public async Task<bool> SetRoleAsync(string userId, string role)
    {
        if (!Roles.Contains(role) || userId == current.Id) return false;
        var user = await users.FindByIdAsync(userId);
        if (user == null) return false;

        await using var tx = await db.Database.BeginTransactionAsync();
        var old = await users.GetRolesAsync(user);
        if (!(await users.RemoveFromRolesAsync(user, old)).Succeeded) return false;
        if (!(await users.AddToRoleAsync(user, role)).Succeeded) return false;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = current.Id,
            Action = "SetRole",
            TableName = "AspNetUsers",
            RecordId = userId,
            Changes = $"{string.Join(",", old)} -> {role}"
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }

    public Task<List<AuditLog>> GetLogsAsync(int page) =>
        db.AuditLogs.AsNoTracking().OrderByDescending(x => x.Id)
            .Skip((Math.Max(page, 1) - 1) * 20).Take(20).ToListAsync();
}