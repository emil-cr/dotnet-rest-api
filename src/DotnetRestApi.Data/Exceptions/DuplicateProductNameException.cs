namespace org.company.data.Exceptions;

public sealed class DuplicateProductNameException(Exception innerException)
    : Exception("A product with the same name already exists.", innerException);
