using System.Text.Json;
using HrManagement.Application.Abstractions;
using HrManagement.Domain.Abstractions;
using HrManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HrManagement.Infrastructure.Persistence;

public sealed class AuditSaveChangesInterceptor(
    ICurrentUserService currentUser,
    IClock clock) : SaveChangesInterceptor
{
    private static readonly HashSet<string> ExcludedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(UserAccount.PasswordHash),
        nameof(RefreshToken.TokenHash),
        nameof(RefreshToken.ReplacedByTokenHash)
    };

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not AppDbContext db)
            return base.SavingChangesAsync(eventData, result, cancellationToken);

        var now = clock.UtcNow;

        foreach (var entry in db.ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.UpdatedAtUtc = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
            }
        }

        if (db.DisableAudit)
            return base.SavingChangesAsync(eventData, result, cancellationToken);

        var auditEntries = new List<AuditLog>();
        foreach (var entry in db.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog || entry.State is EntityState.Detached or EntityState.Unchanged)
                continue;

            var entityName = entry.Entity.GetType().Name;
            var entityId = GetEntityId(entry);
            var action = entry.State switch
            {
                EntityState.Added => "Created",
                EntityState.Modified => "Modified",
                EntityState.Deleted => "Deleted",
                _ => "Unknown"
            };

            string? oldJson = null;
            string? newJson = null;

            if (entry.State == EntityState.Added)
            {
                var newValues = entry.Properties
                    .Where(p => !ExcludedProperties.Contains(p.Metadata.Name))
                    .ToDictionary(p => p.Metadata.Name, p => p.CurrentValue);
                newJson = JsonSerializer.Serialize(newValues);
            }
            else if (entry.State == EntityState.Deleted)
            {
                var oldValues = entry.Properties
                    .Where(p => !ExcludedProperties.Contains(p.Metadata.Name))
                    .ToDictionary(p => p.Metadata.Name, p => p.OriginalValue);
                oldJson = JsonSerializer.Serialize(oldValues);
            }
            else if (entry.State == EntityState.Modified)
            {
                var oldValues = new Dictionary<string, object?>();
                var newValues = new Dictionary<string, object?>();

                foreach (var prop in entry.Properties)
                {
                    if (ExcludedProperties.Contains(prop.Metadata.Name))
                        continue;

                    if (prop.IsModified && !Equals(prop.OriginalValue, prop.CurrentValue))
                    {
                        oldValues[prop.Metadata.Name] = prop.OriginalValue;
                        newValues[prop.Metadata.Name] = prop.CurrentValue;
                    }
                }

                if (oldValues.Count == 0 && newValues.Count == 0)
                    continue;

                oldJson = JsonSerializer.Serialize(oldValues);
                newJson = JsonSerializer.Serialize(newValues);
            }

            auditEntries.Add(new AuditLog
            {
                UserAccountId = currentUser.UserId,
                UserEmail = currentUser.Email,
                EntityName = entityName,
                EntityId = entityId,
                Action = action,
                OldValuesJson = oldJson,
                NewValuesJson = newJson,
                TimestampUtc = now
            });
        }

        if (auditEntries.Count > 0)
            db.AuditLogs.AddRange(auditEntries);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static string GetEntityId(EntityEntry entry)
    {
        var idProp = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey());
        return idProp?.CurrentValue?.ToString() ?? string.Empty;
    }
}
