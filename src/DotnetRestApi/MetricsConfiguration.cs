using System.Diagnostics;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace org.company.api;

public static class MetricsConfiguration
{
    internal static readonly object ProjectIdItemKey = new();

    public static void AddApiMetrics(this IServiceCollection services)
    {
        services.AddSingleton<ProjectMetrics>();
        services.AddSingleton<WorkItemMetrics>();
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("dotnet-rest-api"))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(ProjectMetrics.MeterName)
                .AddMeter(WorkItemMetrics.MeterName)
                .AddView("projects.api.request.duration", DurationView())
                .AddView("sprints.api.request.duration", DurationView())
                .AddView("stories.api.request.duration", DurationView())
                .AddPrometheusExporter());
    }

    public static void UseApiMetrics(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var endpoint = context.GetEndpoint()?.Metadata.GetMetadata<ProjectEndpointMetadata>();
            var workItemEndpoint = context.GetEndpoint()?.Metadata.GetMetadata<WorkItemEndpointMetadata>();
            if (endpoint is not null)
            {
                var started = Stopwatch.GetTimestamp();
                var metrics = context.RequestServices.GetRequiredService<ProjectMetrics>();
                context.Response.OnCompleted(() =>
                {
                    metrics.Record(endpoint, context.Response.StatusCode, Stopwatch.GetElapsedTime(started).TotalSeconds);
                    return Task.CompletedTask;
                });
            }
            else if (workItemEndpoint is not null)
            {
                var started = Stopwatch.GetTimestamp();
                var metrics = context.RequestServices.GetRequiredService<WorkItemMetrics>();
                context.Response.OnCompleted(() =>
                {
                    var statusCode = context.Response.StatusCode;
                    int? projectId = null;
                    if (workItemEndpoint.IncludeProjectId && statusCode is >= 200 and < 300)
                    {
                        projectId = context.Items.TryGetValue(ProjectIdItemKey, out var value) && value is int id
                            ? id
                            : throw new InvalidOperationException("The resolved project ID is required for project-sprint metrics.");
                    }
                    metrics.Record(workItemEndpoint, statusCode, Stopwatch.GetElapsedTime(started).TotalSeconds, projectId);
                    return Task.CompletedTask;
                });
            }

            await next(context);
        });
    }

    public static void MapApiMetrics(this WebApplication app)
    {
        app.MapPrometheusScrapingEndpoint()
            .DisableHttpMetrics()
            .AllowAnonymous()
            .ExcludeFromDescription();
    }

    private static ExplicitBucketHistogramConfiguration DurationView() =>
        new() { Boundaries = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10] };
}
