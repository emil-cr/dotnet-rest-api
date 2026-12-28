using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using org.company.data.Repositories;

namespace org.company.business.Messaging;

public sealed class KafkaSprintClosedConsumer(
    IConsumer<string, string> consumer,
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaOptions> options,
    ILogger<KafkaSprintClosedConsumer> logger,
    KafkaMetrics metrics) : KafkaSprintEventConsumer<SprintClosedEvent>(
        consumer, scopeFactory, options.Value.SprintClosedTopic, options.Value.SprintClosedConsumerGroup, logger, metrics)
{
    protected override bool IsValid(SprintClosedEvent message) =>
        message.EventId != Guid.Empty && message.ProjectId > 0 && message.SprintId > 0 && message.ClosedAt != default;

    protected override Task<int> UpdateStoriesAsync(IStoryRepository repository, SprintClosedEvent message, CancellationToken cancellationToken) =>
        repository.CloseStoriesBySprintIdAsync(message.ProjectId, message.SprintId, cancellationToken);
}
