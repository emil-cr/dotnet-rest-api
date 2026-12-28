using System.Text.Json;
using System.Diagnostics;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using org.company.data.Repositories;

namespace org.company.business.Messaging;

public abstract class KafkaSprintEventConsumer<TEvent>(
    IConsumer<string, string> consumer,
    IServiceScopeFactory scopeFactory,
    string topic,
    string group,
    ILogger logger,
    KafkaMetrics metrics) : BackgroundService where TEvent : class
{
    protected abstract bool IsValid(TEvent message);
    protected abstract Task<int> UpdateStoriesAsync(IStoryRepository repository, TEvent message, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var phase = "subscribe";
        try
        {
            consumer.Subscribe(topic);
            while (!stoppingToken.IsCancellationRequested)
            {
                phase = "consume";
                var result = consumer.Consume(stoppingToken);
                var started = Stopwatch.GetTimestamp();
                var outcome = "error";
                phase = "process";
                try
                {
                    using var json = JsonDocument.Parse(result.Message.Value);
                    if (json.RootElement.ValueKind != JsonValueKind.Object
                        || !json.RootElement.TryGetProperty("eventType", out var eventType)
                        || eventType.ValueKind != JsonValueKind.String
                        || eventType.GetString() != typeof(TEvent).Name)
                    {
                        throw new JsonException($"Expected a {typeof(TEvent).Name}.");
                    }
                    var message = json.RootElement.Deserialize<TEvent>(JsonSerializerOptions.Web);
                    if (message is null || !IsValid(message))
                    {
                        throw new JsonException($"{typeof(TEvent).Name} contains missing or invalid fields.");
                    }

                    int updated;
                    await using (var scope = scopeFactory.CreateAsyncScope())
                    {
                        var repository = scope.ServiceProvider.GetRequiredService<IStoryRepository>();
                        updated = await UpdateStoriesAsync(repository, message, stoppingToken);
                        metrics.RecordStoriesUpdated(topic, group, typeof(TEvent).Name, updated);
                    }
                    phase = "commit";
                    consumer.Commit(result);
                    outcome = "success";
                    logger.LogInformation("Processed {EventType} at {TopicPartitionOffset}; updated {StoryCount} stories",
                        typeof(TEvent).Name, result.TopicPartitionOffset, updated);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    outcome = "cancelled";
                    throw;
                }
                finally
                {
                    metrics.RecordProcessing(topic, group, typeof(TEvent).Name, outcome, Stopwatch.GetElapsedTime(started).TotalSeconds);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            metrics.RecordConsumerError(topic, group, typeof(TEvent).Name, phase);
            logger.LogError(exception, "{EventType} consumer failed on {Topic}; the unsuccessful message offset was not committed",
                typeof(TEvent).Name, topic);
            throw;
        }
        finally
        {
            try
            {
                consumer.Close();
            }
            catch (Exception exception)
            {
                metrics.RecordConsumerError(topic, group, typeof(TEvent).Name, "close");
                logger.LogError(exception, "{EventType} consumer failed to close on {Topic}", typeof(TEvent).Name, topic);
                throw;
            }
        }
    }
}
