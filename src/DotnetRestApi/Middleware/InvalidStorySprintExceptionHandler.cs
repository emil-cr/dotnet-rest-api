using Microsoft.AspNetCore.Diagnostics;
using org.company.business.Exceptions;

namespace org.company.api.Middleware;

public sealed class InvalidStorySprintExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<InvalidStorySprintExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not InvalidStorySprintException invalid)
        {
            return false;
        }

        logger.LogInformation("Story sprint assignment did not match its project");
        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new HttpValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["sprintId"] = [invalid.Message]
            })
            {
                Status = StatusCodes.Status400BadRequest,
                Instance = httpContext.Request.Path
            }
        });
    }
}
