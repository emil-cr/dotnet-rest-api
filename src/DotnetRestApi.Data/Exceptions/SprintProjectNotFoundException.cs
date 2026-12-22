namespace org.company.data.Exceptions;

public sealed class SprintProjectNotFoundException(int projectId, Exception innerException)
    : Exception("The sprint's project does not exist.", innerException)
{
    public int ProjectId { get; } = projectId;
}
