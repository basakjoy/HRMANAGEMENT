using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace HrManagement.Infrastructure.Hubs;

[Authorize]
public sealed class NotificationHub : Hub
{
}
