using HrManagement.Application.Abstractions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace HrManagement.Application.Services;

public sealed class NotificationService(
    IAppDbContext db,
    ICurrentUserService currentUser,
    IClock clock)
{
    public async Task<PagedResult<NotificationDto>> GetMyNotificationsAsync(
        PaginationQuery paging,
        bool unreadOnly = false,
        CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Not authenticated.");

        var query = db.Notifications
            .AsNoTracking()
            .Where(n => n.UserAccountId == userId);

        if (unreadOnly)
            query = query.Where(n => !n.IsRead);

        query = query.OrderByDescending(n => n.CreatedAtUtc);

        var total = await query.CountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.NormalizedPageSize)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.Type, n.IsRead, n.ReadAtUtc, n.ReferenceId, n.CreatedAtUtc))
            .ToListAsync(ct);

        return new PagedResult<NotificationDto>(items, paging.NormalizedPage, paging.NormalizedPageSize, total);
    }

    public async Task<UnreadCountDto> GetUnreadCountAsync(CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Not authenticated.");
        var count = await db.Notifications.CountAsync(n => n.UserAccountId == userId && !n.IsRead, ct);
        return new UnreadCountDto(count);
    }

    public async Task MarkReadAsync(Guid id, CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Not authenticated.");
        var notification = await db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserAccountId == userId, ct)
            ?? throw new NotFoundException("Notification not found.");

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task MarkAllReadAsync(CancellationToken ct = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Not authenticated.");
        var unread = await db.Notifications
            .Where(n => n.UserAccountId == userId && !n.IsRead)
            .ToListAsync(ct);

        if (unread.Count == 0) return;

        foreach (var n in unread)
        {
            n.IsRead = true;
            n.ReadAtUtc = clock.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }
}
