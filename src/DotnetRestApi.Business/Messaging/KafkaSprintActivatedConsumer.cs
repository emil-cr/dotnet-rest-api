using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using org.company.data.Repositories;

namespace org.company.business.Messaging;

public sealed class KafkaSprintActivatedConsumer(
    [FromKeyedServices(nameof(SprintActivatedEvent))] IConsumer<string, string> consumer,
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaOptions> options,
    ILogger<KafkaSprintActivatedConsumer> logger,
    KafkaMetrics metrics) : KafkaSprintEventConsumer<SprintActivatedEvent>(
        consumer, scopeFactory, options.Value.SprintActivatedTopic, options.Value.SprintActivatedConsumerGroup, logger, metrics)
{
    protected override bool IsValid(SprintActivatedEvent message) =>
        message.EventId != Guid.Empty && message.ProjectId > 0 && message.SprintId > 0 && message.ActivatedAt != default;

    protected override Task<int> UpdateStoriesAsync(IStoryRepository repository, SprintActivatedEvent message, CancellationToken cancellationToken) =>
        repository.ReadyStoriesBySprintIdAsync(message.ProjectId, message.SprintId, cancellationToken);
}
