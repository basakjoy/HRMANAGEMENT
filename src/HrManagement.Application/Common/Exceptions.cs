namespace HrManagement.Application.Common;

public abstract class AppException(string message, int statusCode, string title) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
}

public sealed class BadRequestException(string message)
    : AppException(message, 400, "Bad Request");

public sealed class UnauthorizedException(string message)
    : AppException(message, 401, "Unauthorized");

public sealed class ForbiddenException(string message)
    : AppException(message, 403, "Forbidden");

public sealed class NotFoundException(string message)
    : AppException(message, 404, "Not Found");

public sealed class ConflictException(string message)
    : AppException(message, 409, "Conflict");
