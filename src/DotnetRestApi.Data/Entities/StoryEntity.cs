namespace org.company.data.Entities;

public sealed class StoryEntity
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public StoryStatus Status { get; set; } = StoryStatus.New;
    public int ProjectId { get; set; }
    public int? SprintId { get; set; }
    public int? StoryPoints { get; set; }
}
