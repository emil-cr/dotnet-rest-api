namespace org.company.data.Exceptions;

public sealed class ProjectHasStoriesException(Exception innerException)
    : Exception("A project with stories cannot be deleted.", innerException);
