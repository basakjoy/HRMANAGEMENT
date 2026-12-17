using System.Security.Claims;
using HrManagement.Application.Abstractions;
using HrManagement.Domain.Enums;

namespace HrManagement.Api.Services;

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            var raw = User?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public Guid? EmployeeId
    {
        get
        {
            var raw = User?.FindFirstValue("employee_id");
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Email => User?.FindFirstValue(ClaimTypes.Email);

    public Role? Role
    {
        get
        {
            var raw = User?.FindFirstValue(ClaimTypes.Role);
            return Enum.TryParse<Role>(raw, out var role) ? role : null;
        }
    }
}
