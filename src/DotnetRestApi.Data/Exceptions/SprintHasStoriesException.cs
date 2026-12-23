namespace org.company.data.Exceptions;

public sealed class SprintHasStoriesException(Exception innerException)
    : Exception("A sprint with stories cannot be deleted or moved to another project.", innerException);
