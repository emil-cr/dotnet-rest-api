namespace org.company.data.Exceptions;

public sealed class StorySprintNotInProjectException(Exception innerException)
    : Exception("The sprint must exist and belong to the story's project.", innerException);
