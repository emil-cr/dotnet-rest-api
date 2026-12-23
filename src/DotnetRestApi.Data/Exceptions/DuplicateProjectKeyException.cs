namespace org.company.data.Exceptions;

public sealed class DuplicateProjectKeyException(Exception innerException)
    : Exception("A project with the same key already exists.", innerException);
