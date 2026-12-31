using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Mail;
using DAL;
using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BLL.Services;

public record EventDto(int? ClassId, [Required, StringLength(200)] string Title,
    [Required, StringLength(2000)] string Content, bool Sms);

public class MessageSender(IConfiguration config)
{
    private static string Folder =>
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "SentMails")).FullName;

    public async Task SendEmailAsync(string to, string subject, string body)
    {
        using var mail = new MailMessage("noreply@school.local", to,
            subject.ReplaceLineEndings(" "), body);
        using var smtp = new SmtpClient();
        if (config["Smtp:Host"] is { Length: > 0 } host)
        {
            smtp.Host = host;
            smtp.Port = int.Parse(config["Smtp:Port"] ?? "1025");
        }
        else
        {
            smtp.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
            smtp.PickupDirectoryLocation = Folder;
        }
        await smtp.SendMailAsync(mail);
    }

    // SMS giả lập; khi có nhà cung cấp thì thay phần này
    public Task SendSmsAsync(string phone, string text) => File.AppendAllTextAsync(
        Path.Combine(Folder, "sms.txt"), $"{DateTime.Now:dd/MM HH:mm} | {phone} | {text}\n");
}

public class AlertService(AppDbContext db, UserManager<AppUser> users, MessageSender sender)
{
    [DisableConcurrentExecution(60)]
    public async Task SendAbsenceAsync(int classId, string date)
    {
        var day = DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var marks = await db.Attendances
            .Include(a => a.Student!).ThenInclude(s => s.Parent)
            .Where(a => a.Date == day && a.Student!.ClassRoomId == classId
                        && a.Status == AttendanceStatus.Absent)
            .ToListAsync();

        foreach (var a in marks)
        {
            var key = a.Id.ToString();
            var parent = a.Student!.Parent;
            if (parent == null || await db.AuditLogs.AnyAsync(l =>
                    l.Action == "AbsenceAlert" && l.RecordId == key)) continue;

            var text = $"Học sinh {a.Student.FullName} vắng không phép ngày {day:dd/MM/yyyy}.";
            await sender.SendSmsAsync(parent.Phone, text);
            if (!string.IsNullOrWhiteSpace(parent.Email))
                await sender.SendEmailAsync(parent.Email, "Cảnh báo nghỉ học", text);
            if (parent.UserId != null)
                db.Notifications.Add(new Notification
                { UserId = parent.UserId, Title = "Cảnh báo nghỉ học", Content = text });
            db.AuditLogs.Add(new AuditLog
            { Action = "AbsenceAlert", TableName = "Attendances", RecordId = key });
            await db.SaveChangesAsync();
        }
    }

    public async Task SendResetAsync(string email)
    {
        var user = await users.FindByEmailAsync(email);
        if (user == null) return;
        var token = await users.GeneratePasswordResetTokenAsync(user);
        await sender.SendEmailAsync(email, "Đặt lại mật khẩu", "Mã đặt lại mật khẩu:\n" + token);
    }
}

public class NoticeService(AppDbContext db, ICurrentUser current, IBackgroundJobClient jobs)
{
    public async Task<(Result, int)> SendEventAsync(bool isAdmin, EventDto d)
    {
        if (d.ClassId == null && !isAdmin) return (Result.Invalid, 0);
        if (d.ClassId != null && !await db.Classes.AnyAsync(c => c.Id == d.ClassId
                && (isAdmin || c.Teacher!.UserId == current.Id))) return (Result.NotFound, 0);

        var parents = await db.Parents.Where(p => db.Students.Any(s => s.ParentId == p.Id
            && (d.ClassId == null || s.ClassRoomId == d.ClassId))).ToListAsync();

        foreach (var p in parents.Where(p => p.UserId != null))
            db.Notifications.Add(new Notification
            { UserId = p.UserId!, Title = d.Title, Content = d.Content });
        await db.SaveChangesAsync();

        foreach (var p in parents)
        {
            var (mail, phone) = (p.Email, p.Phone);
            if (!string.IsNullOrWhiteSpace(mail))
                jobs.Enqueue<MessageSender>(s => s.SendEmailAsync(mail, d.Title, d.Content));
            if (d.Sms)
                jobs.Enqueue<MessageSender>(s => s.SendSmsAsync(phone, d.Title));
        }
        return (Result.Ok, parents.Count);
    }

    public async Task<object> MineAsync() => await db.Notifications
        .Where(n => n.UserId == current.Id).OrderByDescending(n => n.Id).Take(50)
        .Select(n => new
        {
            n.Id,
            n.Title,
            n.Content,
            n.IsRead,
            CreatedAt = DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc)
        }).ToListAsync();

    public async Task<Result> ReadAsync(int id)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == current.Id);
        if (n == null) return Result.NotFound;
        n.IsRead = true;
        await db.SaveChangesAsync();
        return Result.Ok;
    }
}