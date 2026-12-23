namespace org.company.data.Exceptions;

public sealed class StoryProjectNotFoundException(int projectId, Exception innerException)
    : Exception($"Project {projectId} was not found.", innerException)
{
    public int ProjectId { get; } = projectId;
}
