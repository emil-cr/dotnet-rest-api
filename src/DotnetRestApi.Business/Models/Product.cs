namespace org.company.business.Models;

public sealed record Product(int Id, string Name, decimal Price, string? CreatedBy, string? ChangedBy);