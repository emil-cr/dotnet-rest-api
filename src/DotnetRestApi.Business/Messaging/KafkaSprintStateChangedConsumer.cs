using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using org.company.business.Services;
using org.company.data.Entities;

namespace org.company.business.Messaging;

public sealed class KafkaSprintStateChangedConsumer(
    IConsumer<string, string> consumer,
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaOptions> options,
    ILogger<KafkaSprintStateChangedConsumer> logger,
    KafkaMetrics metrics) : KafkaSprintEventConsumer<SprintStateChangedEvent>(
        consumer, scopeFactory, options.Value.SprintStateChangedTopic, options.Value.SprintStateChangedConsumerGroup, logger, metrics)
{
    protected override bool IsValid(SprintStateChangedEvent message) =>
        message.EventId != Guid.Empty && message.ProjectId > 0 && message.SprintId > 0 && message.Timestamp != default
        && (message.LastState, message.NewState) is (SprintState.New, SprintState.Active) or (SprintState.Active, SprintState.Closed);

    protected override Task<int> ProcessEventAsync(IStoryService storyService, SprintStateChangedEvent message, CancellationToken cancellationToken) =>
        message.NewState switch
        {
            SprintState.Active => storyService.MakeReadySprintStoriesAsync(message.ProjectId, message.SprintId, cancellationToken),
            SprintState.Closed => storyService.CloseSprintStoriesAsync(message.ProjectId, message.SprintId, cancellationToken),
            _ => throw new InvalidOperationException($"Unsupported sprint state '{message.NewState}'.")
        };
}
