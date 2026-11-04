namespace org.company.api.Models;

/// <summary>Represents a product returned by the API.</summary>
public sealed record Product(int Id, string Name, decimal Price);