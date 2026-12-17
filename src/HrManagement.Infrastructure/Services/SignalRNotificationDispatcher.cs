using HrManagement.Application.Abstractions;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Entities;
using HrManagement.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace HrManagement.Infrastructure.Services;

public sealed class SignalRNotificationDispatcher(
    IAppDbContext db,
    IHubContext<NotificationHub> hubContext) : INotificationDispatcher
{
    public async Task SendAsync(
        Guid userAccountId,
        string title,
        string message,
        string type = "Info",
        string? referenceId = null,
        CancellationToken ct = default)
    {
        var notification = new Notification
        {
            UserAccountId = userAccountId,
            Title = title,
            Message = message,
            Type = type,
            IsRead = false,
            ReferenceId = referenceId
        };

        db.Notifications.Add(notification);
        await db.SaveChangesAsync(ct);

        var dto = new NotificationDto(
            notification.Id,
            notification.Title,
            notification.Message,
            notification.Type,
            notification.IsRead,
            notification.ReadAtUtc,
            notification.ReferenceId,
            notification.CreatedAtUtc);

        await hubContext.Clients
            .User(userAccountId.ToString())
            .SendAsync("ReceiveNotification", dto, ct);
    }
}
