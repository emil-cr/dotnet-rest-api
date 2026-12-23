namespace org.company.api;

public sealed record WorkItemEndpointMetadata(
    WorkItemResource Resource, string Version, string Operation, bool IncludeProjectId = false);
