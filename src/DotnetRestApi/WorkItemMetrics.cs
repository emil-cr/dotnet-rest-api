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

    public void Record(SprintEndpointMetadata endpoint, int statusCode, double elapsedSeconds, int? projectId) =>
        sprints.Record(endpoint.Version, endpoint.Operation, statusCode, elapsedSeconds, projectId);

    public void Record(StoryEndpointMetadata endpoint, int statusCode, double elapsedSeconds) =>
        stories.Record(endpoint.Version, endpoint.Operation, statusCode, elapsedSeconds);

    public void Dispose() => meter.Dispose();
}
