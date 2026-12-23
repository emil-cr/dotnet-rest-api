using System.Diagnostics.Metrics;

namespace org.company.api;

public sealed class ProjectMetrics : IDisposable
{
    public const string MeterName = "DotnetRestApi.Projects";

    private readonly Meter meter = new(MeterName);
    private readonly ApiMetricSet metrics;

    public ProjectMetrics()
    {
        metrics = new ApiMetricSet(meter, "projects", "project.operation");
    }

    public void Record(ProjectEndpointMetadata endpoint, int statusCode, double elapsedSeconds)
        => metrics.Record(endpoint.Version, endpoint.Operation, statusCode, elapsedSeconds);

    public void Dispose() => meter.Dispose();
}
