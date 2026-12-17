using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class AuditLogService(IAppDbContext db)
{
    public async Task<PagedResult<AuditLogDto>> QueryAsync(
        PaginationQuery paging,
        string? entityName = null,
        string? action = null,
        string? userEmail = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(entityName))
            query = query.Where(a => a.EntityName == entityName.Trim());
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(a => a.Action == action.Trim());
        if (!string.IsNullOrWhiteSpace(userEmail))
            query = query.Where(a => a.UserEmail != null && a.UserEmail.ToLower().Contains(userEmail.Trim().ToLower()));
        if (fromUtc.HasValue)
            query = query.Where(a => a.TimestampUtc >= fromUtc.Value);
        if (toUtc.HasValue)
            query = query.Where(a => a.TimestampUtc <= toUtc.Value);

        query = query.OrderByDescending(a => a.TimestampUtc);

        var total = await query.CountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize)
            .Select(a => new AuditLogDto(
                a.Id,
                a.UserAccountId,
                a.UserEmail,
                a.EntityName,
                a.EntityId,
                a.Action,
                a.OldValuesJson,
                a.NewValuesJson,
                a.TimestampUtc))
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }
}
