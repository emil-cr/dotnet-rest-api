namespace org.company.business.Models;

public sealed record Project(int Id, string Name, string Description, DateTime CreatedAt);
