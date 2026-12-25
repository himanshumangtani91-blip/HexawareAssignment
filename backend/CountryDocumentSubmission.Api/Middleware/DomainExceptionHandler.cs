using CountryDocumentSubmission.Api.Constants;
using CountryDocumentSubmission.Api.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CountryDocumentSubmission.Api.Middleware;

public sealed class DomainExceptionHandler(ILogger<DomainExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails? problemDetails = exception switch
        {
            DomainException domainEx => new ProblemDetails
            {
                Status = domainEx.StatusCode,
                Title = domainEx.ErrorCode,
                Detail = domainEx.Message,
                Instance = httpContext.Request.Path
            },
            DbUpdateConcurrencyException => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = ErrorCodes.ConcurrencyConflict,
                Detail = ErrorMessages.ConcurrencyConflict,
                Instance = httpContext.Request.Path
            },
            _ => null
        };

        if (problemDetails is null)
        {
            return false;
        }

        logger.LogWarning(exception, "Handled domain/concurrency error ({Status}): {Message}",
            problemDetails.Status, problemDetails.Detail);

        httpContext.Response.StatusCode = problemDetails.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
