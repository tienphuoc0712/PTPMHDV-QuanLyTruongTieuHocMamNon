using System.ComponentModel.DataAnnotations;
using DAL;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public record MessageDto([Required] string ReceiverId,
    [Required, StringLength(1000)] string Content);

public class MessageService(AppDbContext db, ICurrentUser current)
{
    private IQueryable<AppUser> Contacts(bool isAdmin)
    {
        var me = current.Id;
        var others = db.Users.Where(u => u.Id != me);
        if (isAdmin) return others;

        var admins = from ur in db.UserRoles
                     join r in db.Roles on ur.RoleId equals r.Id
                     where r.Name == "Admin"
                     select ur.UserId;
        var parents = db.Students.Where(s => s.ClassRoom!.Teacher!.UserId == me)
            .Select(s => s.Parent!.UserId);
        var teachers = db.Students.Where(s => s.Parent!.UserId == me)
            .Select(s => s.ClassRoom!.Teacher!.UserId);

        return others.Where(u => admins.Contains(u.Id)
            || parents.Contains(u.Id) || teachers.Contains(u.Id));
    }

    public async Task<object> ContactsAsync(bool isAdmin)
    {
        var me = current.Id;
        return await Contacts(isAdmin).OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                Unread = db.Messages.Count(m => m.SenderId == u.Id && m.ReceiverId == me && !m.IsRead)
            }).ToListAsync();
    }

    public async Task<object?> ThreadAsync(bool isAdmin, string otherId)
    {
        var me = current.Id;
        if (!await Contacts(isAdmin).AnyAsync(u => u.Id == otherId)) return null;

        var list = await db.Messages
            .Where(m => (m.SenderId == me && m.ReceiverId == otherId)
                     || (m.SenderId == otherId && m.ReceiverId == me))
            .OrderByDescending(m => m.Id).Take(100).ToListAsync();

        foreach (var m in list.Where(m => m.ReceiverId == me && !m.IsRead)) m.IsRead = true;
        await db.SaveChangesAsync();

        return list.OrderBy(m => m.Id).Select(m => new
        {
            m.Id,
            Mine = m.SenderId == me,
            m.Content,
            CreatedAt = DateTime.SpecifyKind(m.CreatedAt, DateTimeKind.Utc)
        }).ToList();
    }

    public async Task<Result> SendAsync(bool isAdmin, MessageDto d)
    {
        if (!await Contacts(isAdmin).AnyAsync(u => u.Id == d.ReceiverId)) return Result.NotFound;
        db.Messages.Add(new Message
        {
            SenderId = current.Id!,
            ReceiverId = d.ReceiverId,
            Content = d.Content.Trim()
        });
        await db.SaveChangesAsync();
        return Result.Ok;
    }
}