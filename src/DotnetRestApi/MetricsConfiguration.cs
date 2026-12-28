using System.Diagnostics;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using org.company.business.Messaging;

namespace org.company.api;

public static class MetricsConfiguration
{
    internal static readonly object ProjectIdItemKey = new();

    public static void AddApiMetrics(this IServiceCollection services, IConfiguration configuration)
    {
        var excludedInstruments = configuration.GetSection("Metrics:ExcludedInstruments").Get<string[]>() ?? [];
        foreach (var pattern in excludedInstruments)
        {
            if (string.IsNullOrWhiteSpace(pattern)
                || pattern.Trim() != pattern
                || pattern.IndexOf('*') is var wildcard && wildcard >= 0 && wildcard != pattern.Length - 1)
            {
                throw new InvalidOperationException(
                    "Metrics:ExcludedInstruments entries must be instrument names or prefixes ending in '*'.");
            }
        }

        services.AddSingleton<ProjectMetrics>();
        services.AddSingleton<WorkItemMetrics>();
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("dotnet-rest-api"))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(ProjectMetrics.MeterName)
                .AddMeter(WorkItemMetrics.MeterName)
                .AddMeter(KafkaMetrics.MeterName)
                .AddView(instrument =>
                {
                    if (excludedInstruments.Any(pattern => pattern.EndsWith('*')
                        ? instrument.Name.StartsWith(pattern[..^1], StringComparison.Ordinal)
                        : instrument.Name.Equals(pattern, StringComparison.Ordinal)))
                    {
                        return MetricStreamConfiguration.Drop;
                    }

                    return instrument.Name is "projects.api.request.duration"
                        or "sprints.api.request.duration"
                        or "stories.api.request.duration"
                        or "kafka.producer.publish.duration"
                        or "kafka.consumer.process.duration"
                        ? DurationView()
                        : null;
                })
                .AddPrometheusExporter());
    }

    public static void UseApiMetrics(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var metadata = context.GetEndpoint()?.Metadata;
            var endpoint = metadata?.GetMetadata<ProjectEndpointMetadata>();
            var sprintEndpoint = metadata?.GetMetadata<SprintEndpointMetadata>();
            var storyEndpoint = metadata?.GetMetadata<StoryEndpointMetadata>();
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
            else if (sprintEndpoint is not null)
            {
                var started = Stopwatch.GetTimestamp();
                var metrics = context.RequestServices.GetRequiredService<WorkItemMetrics>();
                context.Response.OnCompleted(() =>
                {
                    var statusCode = context.Response.StatusCode;
                    int? projectId = null;
                    if (sprintEndpoint.IncludeProjectId && statusCode is >= 200 and < 300)
                    {
                        projectId = context.Items.TryGetValue(ProjectIdItemKey, out var value) && value is int id
                            ? id
                            : throw new InvalidOperationException("The resolved project ID is required for project-sprint metrics.");
                    }
                    metrics.Record(sprintEndpoint, statusCode, Stopwatch.GetElapsedTime(started).TotalSeconds, projectId);
                    return Task.CompletedTask;
                });
            }
            else if (storyEndpoint is not null)
            {
                var started = Stopwatch.GetTimestamp();
                var metrics = context.RequestServices.GetRequiredService<WorkItemMetrics>();
                context.Response.OnCompleted(() =>
                {
                    metrics.Record(storyEndpoint, context.Response.StatusCode, Stopwatch.GetElapsedTime(started).TotalSeconds);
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
