namespace org.company.data.Entities;

public sealed class SprintEntity
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public required string State { get; set; }
    public int ProjectId { get; set; }
}
