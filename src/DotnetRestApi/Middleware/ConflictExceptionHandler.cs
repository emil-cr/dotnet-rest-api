using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using org.company.business.Exceptions;

namespace org.company.api.Middleware;

public sealed class ConflictExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ConflictExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ConflictException)
        {
            return false;
        }

        logger.LogInformation(exception, "Catalog operation conflicted with an existing resource");
        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = "A product with the same name already exists.",
                Instance = httpContext.Request.Path
            }
        });
    }
}
