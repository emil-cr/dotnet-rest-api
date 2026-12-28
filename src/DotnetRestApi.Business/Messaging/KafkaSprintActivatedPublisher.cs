using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace org.company.business.Messaging;

public sealed class KafkaSprintActivatedPublisher(
    IProducer<string, string> producer,
    IOptions<KafkaOptions> options,
    ILogger<KafkaSprintActivatedPublisher> logger,
    KafkaMetrics metrics) : KafkaSprintEventPublisher<SprintActivatedEvent>(producer, logger, metrics), ISprintActivatedPublisher
{
    public Task PublishAsync(SprintActivatedEvent message, CancellationToken cancellationToken) =>
        PublishAsync(options.Value.SprintActivatedTopic, message.EventId, message.SprintId, message, cancellationToken);
}
