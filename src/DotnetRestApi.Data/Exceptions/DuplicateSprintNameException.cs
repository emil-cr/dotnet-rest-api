namespace org.company.data.Exceptions;

public sealed class DuplicateSprintNameException(Exception innerException)
    : Exception("A sprint with the same name already exists in this project.", innerException);
