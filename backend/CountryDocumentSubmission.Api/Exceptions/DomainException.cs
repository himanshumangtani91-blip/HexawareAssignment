using CountryDocumentSubmission.Api.Constants;

namespace CountryDocumentSubmission.Api.Exceptions;

public abstract class DomainException(string message, string errorCode, int statusCode) : Exception(message)
{
    public string ErrorCode { get; } = errorCode;
    public int StatusCode { get; } = statusCode;
}

public sealed class NotFoundException(string message, string errorCode = ErrorCodes.NotFound)
    : DomainException(message, errorCode, StatusCodes.Status404NotFound);

public sealed class ForbiddenException(string message, string errorCode = ErrorCodes.Forbidden)
    : DomainException(message, errorCode, StatusCodes.Status403Forbidden);

public sealed class ConflictException(string message, string errorCode = ErrorCodes.InvalidState)
    : DomainException(message, errorCode, StatusCodes.Status409Conflict);

public sealed class ValidationException(string message, string errorCode = ErrorCodes.ValidationFailed)
    : DomainException(message, errorCode, StatusCodes.Status422UnprocessableEntity);
