using System.Text.Json.Serialization;
using org.company.data.Entities;

namespace org.company.business.Messaging;

public sealed record SprintStateChangedEvent(
    Guid EventId,
    int SprintId,
    int ProjectId,
    [property: JsonRequired, JsonConverter(typeof(JsonStringEnumConverter<SprintState>))] SprintState LastState,
    [property: JsonRequired, JsonConverter(typeof(JsonStringEnumConverter<SprintState>))] SprintState NewState,
    DateTimeOffset Timestamp)
{
    public string EventType => nameof(SprintStateChangedEvent);
}
