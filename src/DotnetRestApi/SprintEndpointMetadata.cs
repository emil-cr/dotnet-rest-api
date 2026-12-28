namespace org.company.api;

public sealed record SprintEndpointMetadata(string Version, string Operation, bool IncludeProjectId = false);
