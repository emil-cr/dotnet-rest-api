using System.Globalization;
using System.Diagnostics;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;

namespace org.company.business.Messaging;

public abstract class KafkaSprintEventPublisher<TEvent>(IProducer<string, string> producer, ILogger logger, KafkaMetrics metrics)
{
    protected async Task PublishAsync(string topic, Guid eventId, int sprintId, TEvent message, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var outcome = "error";
        try
        {
            await producer.ProduceAsync(topic, new Message<string, string>
            {
                Key = sprintId.ToString(CultureInfo.InvariantCulture),
                Value = JsonSerializer.Serialize(message, JsonSerializerOptions.Web)
            }, cancellationToken);
            outcome = "success";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            outcome = "cancelled";
            throw;
        }
        catch (KafkaException exception)
        {
            logger.LogError(exception, "Failed to publish {EventType} {EventId} for sprint {SprintId}",
                typeof(TEvent).Name, eventId, sprintId);
            throw;
        }
        finally
        {
            metrics.RecordPublish(topic, typeof(TEvent).Name, outcome, Stopwatch.GetElapsedTime(started).TotalSeconds);
        }
        logger.LogInformation("Published {EventType} {EventId} for sprint {SprintId}", typeof(TEvent).Name, eventId, sprintId);
    }
}
