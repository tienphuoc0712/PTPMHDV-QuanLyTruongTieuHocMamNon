using DAL;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public class ParentService(AppDbContext db)
{
    public async Task<object> GetAllAsync() => await db.Parents.AsNoTracking()
        .OrderBy(p => p.FullName)
        .Select(p => new { p.Id, p.FullName, p.Phone })
        .ToListAsync();
}