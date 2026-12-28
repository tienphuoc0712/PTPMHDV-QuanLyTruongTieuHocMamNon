using System.ComponentModel.DataAnnotations;
using DAL;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public record ResultDto(
    int StudentId,
    [Required, RegularExpression(@"^\d{4}-\d{4}$")] string SchoolYear,
    [Required, RegularExpression("^HK[12]$")] string Term,
    [Required, StringLength(100)] string Subject,
    [Range(0, 10)] decimal? Score,
    [StringLength(1000)] string? Comment);

public class ResultService(AppDbContext db, ICurrentUser current)
{
    private Task<bool> CanEditAsync(bool isAdmin, int studentId) => db.Students.AnyAsync(s =>
        s.Id == studentId && (isAdmin || s.ClassRoom!.Teacher!.UserId == current.Id));

    public async Task<object?> ListAsync(bool isAdmin, int studentId, string? year, string? term)
    {
        var visible = await db.Students.AnyAsync(s => s.Id == studentId && (isAdmin
            || s.ClassRoom!.Teacher!.UserId == current.Id || s.Parent!.UserId == current.Id));
        if (!visible) return null;

        var q = db.Reports.AsNoTracking().Where(r => r.StudentId == studentId);
        if (!string.IsNullOrEmpty(year)) q = q.Where(r => r.SchoolYear == year);
        if (!string.IsNullOrEmpty(term)) q = q.Where(r => r.Term == term);

        var items = await q.OrderByDescending(r => r.SchoolYear).ThenBy(r => r.Term)
            .ThenBy(r => r.Subject)
            .Select(r => new { r.Id, r.SchoolYear, r.Term, r.Subject, r.Score, r.Comment })
            .ToListAsync();
        var scores = items.Where(x => x.Score != null).Select(x => x.Score!.Value).ToList();
        decimal? average = scores.Count > 0 ? Math.Round(scores.Average(), 2) : null;
        return new { items, average };
    }

    public async Task<Result> SaveAsync(bool isAdmin, ResultDto d)
    {
        if (!await CanEditAsync(isAdmin, d.StudentId)) return Result.NotFound;
        if (d.Score == null && string.IsNullOrWhiteSpace(d.Comment)) return Result.Invalid;

        var subject = d.Subject.Trim();
        var r = await db.Reports.FirstOrDefaultAsync(x => x.StudentId == d.StudentId
            && x.SchoolYear == d.SchoolYear && x.Term == d.Term && x.Subject == subject);
        if (r == null)
            db.Reports.Add(r = new Report
            {
                StudentId = d.StudentId,
                SchoolYear = d.SchoolYear,
                Term = d.Term,
                Subject = subject
            });
        r.Score = d.Score;
        r.Comment = d.Comment?.Trim();
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Result.Conflict; }
        return Result.Ok;
    }

    public async Task<Result> DeleteAsync(bool isAdmin, int id)
    {
        var r = await db.Reports.FirstOrDefaultAsync(x => x.Id == id);
        if (r == null || !await CanEditAsync(isAdmin, r.StudentId)) return Result.NotFound;
        db.Reports.Remove(r);
        await db.SaveChangesAsync();
        return Result.Ok;
    }
}