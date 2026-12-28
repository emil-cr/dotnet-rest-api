using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace org.company.business.Messaging;

public sealed class KafkaSprintStateChangedPublisher(
    IProducer<string, string> producer,
    IOptions<KafkaOptions> options,
    ILogger<KafkaSprintStateChangedPublisher> logger,
    KafkaMetrics metrics) : KafkaSprintEventPublisher<SprintStateChangedEvent>(producer, logger, metrics), ISprintStateChangedPublisher
{
    public Task PublishAsync(SprintStateChangedEvent message, CancellationToken cancellationToken) =>
        PublishAsync(options.Value.SprintStateChangedTopic, message.EventId, message.SprintId, message, cancellationToken);
}
