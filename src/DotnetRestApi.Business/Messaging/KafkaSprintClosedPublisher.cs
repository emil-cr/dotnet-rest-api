using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace org.company.business.Messaging;

public sealed class KafkaSprintClosedPublisher(
    IProducer<string, string> producer,
    IOptions<KafkaOptions> options,
    ILogger<KafkaSprintClosedPublisher> logger,
    KafkaMetrics metrics) : KafkaSprintEventPublisher<SprintClosedEvent>(producer, logger, metrics), ISprintClosedPublisher
{
    public Task PublishAsync(SprintClosedEvent message, CancellationToken cancellationToken) =>
        PublishAsync(options.Value.SprintClosedTopic, message.EventId, message.SprintId, message, cancellationToken);
}
