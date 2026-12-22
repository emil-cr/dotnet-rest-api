namespace org.company.business.Exceptions;

public sealed class ConflictException(string message, Exception innerException)
    : Exception(message, innerException);
