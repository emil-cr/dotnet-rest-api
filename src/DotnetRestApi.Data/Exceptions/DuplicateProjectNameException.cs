namespace org.company.data.Exceptions;

public sealed class DuplicateProjectNameException(Exception innerException)
    : Exception("A project with the same name already exists.", innerException);
