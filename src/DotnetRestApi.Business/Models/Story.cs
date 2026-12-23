namespace org.company.business.Models;

public sealed record Story(int Id, string Name, string Description, string Status, int ProjectId, int? SprintId, int? StoryPoints);
