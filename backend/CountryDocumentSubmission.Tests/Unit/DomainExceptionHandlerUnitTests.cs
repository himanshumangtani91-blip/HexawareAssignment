using System.Text.Json;
using CountryDocumentSubmission.Api.Constants;
using CountryDocumentSubmission.Api.Exceptions;
using CountryDocumentSubmission.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CountryDocumentSubmission.Tests.Unit;

public sealed class DomainExceptionHandlerUnitTests
{
    [Theory]
    [MemberData(nameof(MappedExceptions))]
    public async Task TryHandleAsync_MapsKnownDomainAndConcurrencyExceptionsToProblemDetails(
        Exception exception,
        int expectedStatus,
        string expectedTitle)
    {
        var handler = new DomainExceptionHandler(NullLogger<DomainExceptionHandler>.Instance);
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/submissions/1";
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(expectedStatus, context.Response.StatusCode);

        context.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            context.Response.Body,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(problem);
        Assert.Equal(expectedStatus, problem!.Status);
        Assert.Equal(expectedTitle, problem.Title);
        Assert.Equal("/api/submissions/1", problem.Instance);
    }

    [Fact]
    public async Task TryHandleAsync_ReturnsFalseForUnhandledUnexpectedExceptions()
    {
        var handler = new DomainExceptionHandler(NullLogger<DomainExceptionHandler>.Instance);
        var context = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException("Unexpected failure"),
            CancellationToken.None);

        Assert.False(handled);
    }

    public static TheoryData<Exception, int, string> MappedExceptions => new()
    {
        { new NotFoundException("Missing submission"), StatusCodes.Status404NotFound, ErrorCodes.NotFound },
        { new ForbiddenException("Access denied"), StatusCodes.Status403Forbidden, ErrorCodes.Forbidden },
        { new ConflictException("Invalid transition"), StatusCodes.Status409Conflict, ErrorCodes.InvalidState },
        { new ValidationException("Invalid input"), StatusCodes.Status422UnprocessableEntity, ErrorCodes.ValidationFailed },
        { new DbUpdateConcurrencyException("Concurrency race"), StatusCodes.Status409Conflict, ErrorCodes.ConcurrencyConflict }
    };
}
