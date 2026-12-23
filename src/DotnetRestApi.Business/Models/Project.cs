namespace org.company.business.Models;

public sealed record Project(int Id, string Key, string Name, string Description, DateTime CreatedAt);
