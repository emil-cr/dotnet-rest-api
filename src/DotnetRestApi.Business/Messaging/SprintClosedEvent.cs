namespace org.company.business.Messaging;

public sealed record SprintClosedEvent(Guid EventId, int SprintId, int ProjectId, DateTimeOffset ClosedAt)
{
    public string EventType => nameof(SprintClosedEvent);
}
