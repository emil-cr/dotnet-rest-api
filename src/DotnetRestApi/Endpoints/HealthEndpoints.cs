using Microsoft.AspNetCore.Http.HttpResults;

namespace org.company.api.Endpoints;

public static class HealthEndpoints
{
    public static void MapHealth(this WebApplication app)
    {
        app.MapGet("/health", GetHealth)
            .WithName("Health")
            .WithSummary("Get API health status.")
            .WithDescription("Returns the health status of the API. No authentication required.")
            .Produces<HealthResponse>(StatusCodes.Status200OK)
            .ExcludeFromDescription()
            .AllowAnonymous();
    }

    private static Ok<HealthResponse> GetHealth() =>
        TypedResults.Ok(new HealthResponse
        {
            Status = "healthy",
            Timestamp = DateTime.UtcNow,
            Version = GetApiVersion()
        });

    private static string GetApiVersion()
    {
        var version = typeof(Program).Assembly
            .GetName()
            .Version
            ?.ToString() ?? "unknown";
        return version;
    }
}

public sealed class HealthResponse
{
    public required string Status { get; set; }
    public required DateTime Timestamp { get; set; }
    public required string Version { get; set; }
}
