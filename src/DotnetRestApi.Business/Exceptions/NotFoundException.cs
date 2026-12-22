namespace org.company.business.Exceptions;

public sealed class NotFoundException(string resource, int id)
    : Exception($"{resource} {id} was not found.")
{
    public string Resource { get; } = resource;
    public int Id { get; } = id;
}
