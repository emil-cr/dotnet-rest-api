namespace org.company.business.Exceptions;

public sealed class InvalidStorySprintException(Exception innerException)
    : Exception("The sprint must exist and belong to the story's project.", innerException);
