using System.Diagnostics.Metrics;

namespace org.company.api;

public sealed class WorkItemMetrics : IDisposable
{
    public const string MeterName = "DotnetRestApi.WorkItems";

    private readonly Meter meter = new(MeterName);
    private readonly ApiMetricSet sprints;
    private readonly ApiMetricSet stories;

    public WorkItemMetrics()
    {
        sprints = new ApiMetricSet(meter, "sprints", "sprint.operation");
        stories = new ApiMetricSet(meter, "stories", "story.operation");
    }

    public void Record(WorkItemEndpointMetadata endpoint, int statusCode, double elapsedSeconds, int? projectId)
    {
        var metrics = endpoint.Resource switch
        {
            WorkItemResource.Sprint => sprints,
            WorkItemResource.Story => stories,
            _ => throw new InvalidOperationException($"Unknown work item resource: {endpoint.Resource}")
        };
        metrics.Record(endpoint.Version, endpoint.Operation, statusCode, elapsedSeconds, projectId);
    }

    public void Dispose() => meter.Dispose();
}
