using System.ComponentModel.DataAnnotations;
using DAL;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public record HealthDto([StringLength(1000)] string? HealthNote,
    [StringLength(1000)] string? DietNote, int Version);

public class HealthService(AppDbContext db, ICurrentUser current)
{
    public async Task<Result> UpdateAsync(bool isAdmin, int studentId, HealthDto d)
    {
        var s = await db.Students.FirstOrDefaultAsync(x => x.Id == studentId
            && (isAdmin || x.ClassRoom!.Teacher!.UserId == current.Id));
        if (s == null) return Result.NotFound;
        if (s.Version != d.Version) return Result.Conflict;

        s.HealthNote = d.HealthNote?.Trim();
        s.DietNote = d.DietNote?.Trim();
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Result.Conflict; }
        return Result.Ok;
    }
}