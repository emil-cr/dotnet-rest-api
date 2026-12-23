namespace org.company.business.Exceptions;

public sealed class InvalidStorySprintException : Exception
{
    public InvalidStorySprintException()
        : base("The sprint must exist and belong to the story's project.") { }

    public InvalidStorySprintException(Exception innerException)
        : base("The sprint must exist and belong to the story's project.", innerException) { }
}
