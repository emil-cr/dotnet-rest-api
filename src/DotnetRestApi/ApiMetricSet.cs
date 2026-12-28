using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace org.company.api;

internal sealed class ApiMetricSet
{
    private readonly string operationTag;
    private readonly Counter<long> requests;
    private readonly Histogram<double> duration;
    private readonly Counter<long> changes;

    public ApiMetricSet(Meter meter, string resourceName, string operationTag)
    {
        this.operationTag = operationTag;
        requests = meter.CreateCounter<long>($"{resourceName}.api.requests", description: $"Number of {resourceName} API requests.");
        duration = meter.CreateHistogram<double>($"{resourceName}.api.request.duration", unit: "s", description: $"Duration of {resourceName} API requests.");
        changes = meter.CreateCounter<long>($"{resourceName}.api.changes", description: $"Number of successful {resourceName} changes.");
    }

    public void Record(string version, string operation, int statusCode, double elapsedSeconds, int? projectId = null)
    {
        var tags = new TagList
        {
            { "api.version", version },
            { operationTag, operation }
        };
        if (projectId is not null)
        {
            tags.Add("project.id", projectId.Value);
        }

        duration.Record(elapsedSeconds, tags);
        if (statusCode is >= 200 and < 300 && operation is "create" or "update" or "delete" or "activate")
        {
            changes.Add(1, tags);
        }

        tags.Add("http.response.status_code", statusCode);
        requests.Add(1, tags);
    }
}
