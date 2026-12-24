using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace DAL;

public partial class AppDbContext
{
    private readonly ICurrentUser _currentUser;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)
        : base(options) => _currentUser = currentUser;

    public override async Task<int> SaveChangesAsync(bool acceptAll, CancellationToken ct = default)
    {
        var entries = ChangeTracker.Entries<BaseEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        if (entries.Count == 0) return await base.SaveChangesAsync(acceptAll, ct);

        var pending = new List<(BaseEntity Entity, AuditLog Log)>();
        foreach (var e in entries)
        {
            var action = e.State.ToString();
            if (e.State == EntityState.Deleted)      // xóa mềm
            {
                e.State = EntityState.Unchanged;
                e.Property(x => x.IsDeleted).CurrentValue = true;
            }
            if (e.State != EntityState.Added)        // tăng phiên bản
                e.Property(x => x.Version).CurrentValue++;

            var changes = e.Properties
                .Where(p => !p.Metadata.IsPrimaryKey() && (e.State == EntityState.Added || p.IsModified))
                .ToDictionary(p => p.Metadata.Name, p => new
                {
                    Old = e.State == EntityState.Added ? null : p.OriginalValue,
                    New = p.CurrentValue
                });

            pending.Add((e.Entity, new AuditLog
            {
                UserId = _currentUser.Id,
                Action = action,
                TableName = e.Metadata.GetTableName()!,
                Changes = JsonSerializer.Serialize(changes)
            }));
        }

        await using var tx = Database.CurrentTransaction == null
            ? await Database.BeginTransactionAsync(ct) : null;
        var result = await base.SaveChangesAsync(acceptAll, ct);
        foreach (var (entity, log) in pending)
        {
            log.RecordId = entity.Id.ToString();
            AuditLogs.Add(log);
        }
        await base.SaveChangesAsync(acceptAll, ct);
        if (tx != null) await tx.CommitAsync(ct);
        return result;
    }
}