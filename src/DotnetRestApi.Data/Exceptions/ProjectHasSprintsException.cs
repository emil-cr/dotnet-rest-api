namespace org.company.data.Exceptions;

public sealed class ProjectHasSprintsException(Exception innerException)
    : Exception("A project with sprints cannot be deleted.", innerException);
