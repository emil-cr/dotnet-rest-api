using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace org.company.business.Messaging;

public sealed class KafkaMetrics : IDisposable
{
    public const string MeterName = "DotnetRestApi.Kafka";

    private readonly Meter meter = new(MeterName);
    private readonly Counter<long> producerMessages;
    private readonly Histogram<double> publishDuration;
    private readonly Counter<long> consumerMessages;
    private readonly Histogram<double> processDuration;
    private readonly Counter<long> consumerErrors;
    private readonly Counter<long> storiesUpdated;

    public KafkaMetrics()
    {
        producerMessages = meter.CreateCounter<long>("kafka.producer.messages", description: "Completed Kafka publish attempts by outcome.");
        publishDuration = meter.CreateHistogram<double>("kafka.producer.publish.duration", unit: "s", description: "Kafka publish duration.");
        consumerMessages = meter.CreateCounter<long>("kafka.consumer.messages", description: "Kafka message processing attempts by outcome.");
        processDuration = meter.CreateHistogram<double>("kafka.consumer.process.duration", unit: "s", description: "Kafka message processing duration, excluding polling.");
        consumerErrors = meter.CreateCounter<long>("kafka.consumer.errors", description: "Kafka listener failures by phase.");
        storiesUpdated = meter.CreateCounter<long>("kafka.consumer.stories.updated", description: "Stories changed by Kafka listeners.");
    }

    public void RecordPublish(string topic, string eventType, string outcome, double elapsedSeconds)
    {
        var tags = new TagList { { "kafka.topic", topic }, { "event.type", eventType }, { "outcome", outcome } };
        producerMessages.Add(1, tags);
        publishDuration.Record(elapsedSeconds, tags);
    }

    public void RecordProcessing(string topic, string group, string eventType, string outcome, double elapsedSeconds)
    {
        var tags = ConsumerTags(topic, group, eventType);
        tags.Add("outcome", outcome);
        consumerMessages.Add(1, tags);
        processDuration.Record(elapsedSeconds, tags);
    }

    public void RecordConsumerError(string topic, string group, string eventType, string phase)
    {
        var tags = ConsumerTags(topic, group, eventType);
        tags.Add("phase", phase);
        consumerErrors.Add(1, tags);
    }

    public void RecordStoriesUpdated(string topic, string group, string eventType, int count) =>
        storiesUpdated.Add(count, ConsumerTags(topic, group, eventType));

    private static TagList ConsumerTags(string topic, string group, string eventType) =>
        new() { { "kafka.topic", topic }, { "consumer.group", group }, { "event.type", eventType } };

    public void Dispose() => meter.Dispose();
}
