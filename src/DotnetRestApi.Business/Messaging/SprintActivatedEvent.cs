namespace org.company.business.Messaging;

public sealed record SprintActivatedEvent(Guid EventId, int SprintId, int ProjectId, DateTimeOffset ActivatedAt)
{
    public string EventType => nameof(SprintActivatedEvent);
}
