using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using org.company.business.Exceptions;

namespace org.company.api.Middleware;

public sealed class NotFoundExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<NotFoundExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not NotFoundException notFound)
        {
            return false;
        }

        // Returning true suppresses the default exception logging, so log the miss here.
        logger.LogInformation("{Resource} {ResourceId} was not found", notFound.Resource, notFound.Id);

        httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = notFound.Message,
                Instance = httpContext.Request.Path
            }
        });
    }
}
