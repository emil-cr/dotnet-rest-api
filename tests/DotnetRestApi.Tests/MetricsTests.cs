using System.Net;
using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Confluent.Kafka;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using org.company.api;
using org.company.business.Messaging;
using org.company.business.Services;
using org.company.data.Entities;
using Xunit;

namespace org.company.tests;

public sealed class MetricsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExposesAnonymousPrometheusMetricsWithoutChangingApiAuthorization(bool excludeProjectDuration)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        var exclusions = new Dictionary<string, string?>
        {
            ["Metrics:ExcludedInstruments:0"] = "dotnet.gc.*",
            ["Metrics:ExcludedInstruments:1"] = "dotnet.thread_pool.thread.coun"
        };
        if (excludeProjectDuration)
        {
            exclusions["Metrics:ExcludedInstruments:2"] = "projects.api.request.duration";
            exclusions["Metrics:ExcludedInstruments:3"] = "kafka.consumer.process.duration";
        }
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(exclusions).Build();
        builder.Services.AddApiMetrics(configuration);
        builder.Services.AddTestAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        await using var app = builder.Build();
        app.UseRouting();
        app.UseApiMetrics();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapApiMetrics();
        app.MapGet("/probe/{id:int}", (int id) => Results.Ok(id))
            .WithMetadata(new ProjectEndpointMetadata("v1", "get"))
            .AllowAnonymous();
        app.MapGet("/protected", () => Results.Ok());
        await app.StartAsync();

        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/probe/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/protected")).StatusCode);
        GC.Collect();
        GC.WaitForPendingFinalizers();

        using var kafkaMetrics = new KafkaMetrics();
        var producer = CreateClient<IProducer<string, string>>((method, _) =>
            method.Name == nameof(IProducer<string, string>.ProduceAsync)
                ? Task.FromResult(new DeliveryResult<string, string>())
                : throw new NotSupportedException(method.Name));
        var publisher = new KafkaSprintStateChangedPublisher(producer, Options.Create(new KafkaOptions()),
            NullLogger<KafkaSprintStateChangedPublisher>.Instance, kafkaMetrics);
        await publisher.PublishAsync(new SprintStateChangedEvent(Guid.NewGuid(), 123, 456,
            SprintState.Active, SprintState.Closed, DateTimeOffset.UtcNow), CancellationToken.None);
        kafkaMetrics.RecordProcessing("sprint-state-changed", "stories", nameof(SprintStateChangedEvent), "success", 0.02);
        kafkaMetrics.RecordConsumerError("sprint-state-changed", "stories", nameof(SprintStateChangedEvent), "consume");
        kafkaMetrics.RecordStoriesUpdated("sprint-state-changed", "stories", nameof(SprintStateChangedEvent), 3);

        using var response = await client.GetAsync("/metrics");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var metrics = await response.Content.ReadAsStringAsync();
        Assert.Contains("http_server_request_duration_seconds_count", metrics);
        Assert.Contains("http_route=\"/probe/{id:int}\"", metrics);
        Assert.DoesNotContain("http_route=\"/probe/1\"", metrics);
        Assert.DoesNotContain(metrics.Split('\n'), line =>
            line.StartsWith("http_server_request_duration", StringComparison.Ordinal)
            && line.Contains("http_route=\"/metrics\"", StringComparison.Ordinal));
        Assert.DoesNotContain("dotnet_gc_", metrics);
        Assert.Contains("dotnet_thread_pool_thread_count", metrics);
        Assert.Contains("service_name=\"dotnet-rest-api\"", metrics);
        Assert.Contains("projects_api_requests_total", metrics);
        var lines = metrics.Split('\n');
        MetricAssertions.HasValue(lines, "kafka_producer_messages_total", "1",
            "kafka_topic=\"sprint-state-changed\"", "event_type=\"SprintStateChangedEvent\"", "outcome=\"success\"");
        MetricAssertions.HasValue(lines, "kafka_producer_publish_duration_seconds_count", "1", "outcome=\"success\"");
        MetricAssertions.HasValue(lines, "kafka_consumer_messages_total", "1",
            "consumer_group=\"stories\"", "outcome=\"success\"");
        MetricAssertions.HasValue(lines, "kafka_consumer_errors_total", "1", "phase=\"consume\"");
        MetricAssertions.HasValue(lines, "kafka_consumer_stories_updated_total", "3", "consumer_group=\"stories\"");
        if (excludeProjectDuration)
        {
            Assert.DoesNotContain("projects_api_request_duration", metrics);
            Assert.DoesNotContain("kafka_consumer_process_duration", metrics);
        }
        else
        {
            Assert.Contains("projects_api_request_duration", metrics);
            MetricAssertions.HasValue(lines, "kafka_consumer_process_duration_seconds_bucket", "1", "le=\"0.025\"");
            MetricAssertions.HasValue(lines, "kafka_consumer_process_duration_seconds_bucket", "0", "le=\"0.01\"");
        }
    }

    [Theory]
    [InlineData(false, "success")]
    [InlineData(true, "success")]
    [InlineData(false, "error")]
    [InlineData(true, "error")]
    [InlineData(false, "cancelled")]
    [InlineData(true, "cancelled")]
    public async Task RecordsProducerOutcomesAndDurationsWithoutMessageIdentifiers(bool activated, string outcome)
    {
        var topic = "producer-metrics-" + Guid.NewGuid().ToString("N");
        using var measurements = new KafkaMeasurements(topic);
        using var metrics = new KafkaMetrics();
        using var cancellation = new CancellationTokenSource();
        if (outcome == "cancelled")
            cancellation.Cancel();
        var message = new SprintStateChangedEvent(Guid.NewGuid(), 123, 456,
            activated ? SprintState.New : SprintState.Active,
            activated ? SprintState.Active : SprintState.Closed, DateTimeOffset.UtcNow);
        var producer = CreateClient<IProducer<string, string>>((method, arguments) =>
        {
            if (method.Name != nameof(IProducer<string, string>.ProduceAsync))
                throw new NotSupportedException(method.Name);
            var produced = Assert.IsType<Message<string, string>>(arguments![1]);
            Assert.Equal("123", produced.Key);
            Assert.Equal(message, JsonSerializer.Deserialize<SprintStateChangedEvent>(produced.Value, JsonSerializerOptions.Web));
            using var json = JsonDocument.Parse(produced.Value);
            Assert.Equal(7, json.RootElement.EnumerateObject().Count());
            Assert.Equal(activated ? "New" : "Active", json.RootElement.GetProperty("lastState").GetString());
            Assert.Equal(activated ? "Active" : "Closed", json.RootElement.GetProperty("newState").GetString());
            Assert.Equal(message.Timestamp, json.RootElement.GetProperty("timestamp").GetDateTimeOffset());
            return outcome switch
            {
                "success" => Task.FromResult(new DeliveryResult<string, string>()),
                "error" => Task.FromException<DeliveryResult<string, string>>(new KafkaException(new Error(ErrorCode.Local_MsgTimedOut))),
                "cancelled" => Task.FromCanceled<DeliveryResult<string, string>>(cancellation.Token),
                _ => throw new InvalidOperationException("Unknown test outcome.")
            };
        });
        var options = Options.Create(new KafkaOptions { SprintStateChangedTopic = topic });
        Task Publish() => new KafkaSprintStateChangedPublisher(producer, options, NullLogger<KafkaSprintStateChangedPublisher>.Instance, metrics)
            .PublishAsync(message, cancellation.Token);
        if (outcome == "success")
            await Publish();
        else if (outcome == "error")
            await Assert.ThrowsAsync<KafkaException>(Publish);
        else
            await Assert.ThrowsAnyAsync<OperationCanceledException>(Publish);

        var count = Assert.Single(measurements.Values, value => value.Name == "kafka.producer.messages");
        Assert.Equal(1, count.Value);
        Assert.Equal(outcome, count.Tags["outcome"]);
        Assert.Equal(nameof(SprintStateChangedEvent), count.Tags["event.type"]);
        Assert.Equal(new[] { "event.type", "kafka.topic", "outcome" }, count.Tags.Keys.OrderBy(key => key));
        var duration = Assert.Single(measurements.Values, value => value.Name == "kafka.producer.publish.duration");
        Assert.True(duration.Value >= 0);
        Assert.Equal(outcome, duration.Tags["outcome"]);
    }

    [Theory]
    [InlineData(false, "success")]
    [InlineData(true, "success")]
    [InlineData(false, "invalid")]
    [InlineData(true, "missing-last-state")]
    [InlineData(false, "missing-new-state")]
    [InlineData(false, "invalid-transition")]
    [InlineData(true, "unknown-state")]
    [InlineData(true, "update-error")]
    [InlineData(false, "commit-error")]
    [InlineData(true, "consume-error")]
    [InlineData(false, "subscribe-error")]
    [InlineData(false, "cancelled")]
    [InlineData(true, "close-error")]
    public async Task RecordsListenerProcessingErrorsAndDatabaseUpdates(bool activated, string scenario)
    {
        var topic = "consumer-metrics-" + Guid.NewGuid().ToString("N");
        using var measurements = new KafkaMeasurements(topic);
        using var metrics = new KafkaMetrics();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var updateStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var commits = 0;
        var consumes = 0;
        var message = new SprintStateChangedEvent(Guid.NewGuid(), 123, 456,
            activated ? SprintState.New : SprintState.Active,
            activated ? SprintState.Active : SprintState.Closed, DateTimeOffset.UtcNow);
        var payload = JsonSerializer.SerializeToNode(message, JsonSerializerOptions.Web)!.AsObject();
        if (scenario == "missing-last-state")
            payload.Remove("lastState");
        if (scenario == "missing-new-state")
            payload.Remove("newState");
        if (scenario == "invalid-transition")
            payload["lastState"] = "New";
        if (scenario == "unknown-state")
            payload["newState"] = "Unknown";
        var consumer = CreateClient<IConsumer<string, string>>((method, arguments) =>
        {
            switch (method.Name)
            {
                case nameof(IConsumer<string, string>.Subscribe):
                    if (scenario == "subscribe-error")
                        throw new KafkaException(new Error(ErrorCode.Local_AllBrokersDown));
                    return null;
                case nameof(IConsumer<string, string>.Consume):
                    if (scenario == "consume-error")
                        throw new KafkaException(new Error(ErrorCode.Local_AllBrokersDown));
                    if (Interlocked.Increment(ref consumes) == 1)
                        return new ConsumeResult<string, string>
                        {
                            Topic = topic, Partition = 0, Offset = 0,
                            Message = new Message<string, string>
                            {
                                Key = "123", Value = scenario == "invalid" ? "{" : payload.ToJsonString()
                            }
                        };
                    var token = (CancellationToken)arguments![0]!;
                    token.WaitHandle.WaitOne();
                    token.ThrowIfCancellationRequested();
                    throw new InvalidOperationException("Expected consumer shutdown.");
                case nameof(IConsumer<string, string>.Commit):
                    Interlocked.Increment(ref commits);
                    if (scenario == "commit-error")
                        throw new KafkaException(new Error(ErrorCode.Local_AllBrokersDown));
                    return null;
                case nameof(IConsumer<string, string>.Close):
                    if (scenario == "close-error")
                        throw new KafkaException(new Error(ErrorCode.Local_AllBrokersDown));
                    return null;
                default:
                    throw new NotSupportedException(method.Name);
            }
        });
        var storyService = CreateClient<IStoryService>((method, arguments) =>
        {
            if (method.Name is not (nameof(IStoryService.CloseSprintStoriesAsync) or nameof(IStoryService.MakeReadySprintStoriesAsync)))
                throw new NotSupportedException(method.Name);
            Assert.Equal(activated ? nameof(IStoryService.MakeReadySprintStoriesAsync) : nameof(IStoryService.CloseSprintStoriesAsync),
                method.Name);
            Assert.Equal(message.ProjectId, arguments![0]);
            Assert.Equal(message.SprintId, arguments[1]);
            updateStarted.TrySetResult(true);
            if (scenario == "update-error")
                return Task.FromException<int>(new InvalidOperationException("Database update failed."));
            if (scenario == "cancelled")
                return WaitForCancellationAsync((CancellationToken)arguments![2]!);
            return Task.FromResult(3);
        });
        await using var services = new ServiceCollection().AddSingleton(storyService).BuildServiceProvider();
        var options = Options.Create(new KafkaOptions
        {
            SprintStateChangedTopic = topic, SprintStateChangedConsumerGroup = "stories"
        });
        var scopes = services.GetRequiredService<IServiceScopeFactory>();
        using BackgroundService listener = new KafkaSprintStateChangedConsumer(consumer, scopes, options,
            NullLogger<KafkaSprintStateChangedConsumer>.Instance, metrics);
        await listener.StartAsync(CancellationToken.None);
        if (scenario == "cancelled")
        {
            await updateStarted.Task.WaitAsync(timeout.Token);
            await listener.StopAsync(timeout.Token);
        }
        else if (scenario is "success" or "close-error")
        {
            await measurements.ProcessingRecorded.Task.WaitAsync(timeout.Token);
            await listener.StopAsync(timeout.Token);
            if (scenario == "close-error")
                await Assert.ThrowsAsync<KafkaException>(() => listener.ExecuteTask!.WaitAsync(timeout.Token));
        }
        else if (scenario is "invalid" or "missing-last-state" or "missing-new-state" or "invalid-transition" or "unknown-state")
            await Assert.ThrowsAnyAsync<JsonException>(() => listener.ExecuteTask!.WaitAsync(timeout.Token));
        else if (scenario == "update-error")
            await Assert.ThrowsAsync<InvalidOperationException>(() => listener.ExecuteTask!.WaitAsync(timeout.Token));
        else
            await Assert.ThrowsAsync<KafkaException>(() => listener.ExecuteTask!.WaitAsync(timeout.Token));

        if (scenario is "consume-error" or "subscribe-error")
        {
            Assert.DoesNotContain(measurements.Values, value => value.Name == "kafka.consumer.messages");
            Assert.DoesNotContain(measurements.Values, value => value.Name == "kafka.consumer.process.duration");
        }
        else
        {
            var outcome = scenario is "success" or "close-error" ? "success" : scenario == "cancelled" ? "cancelled" : "error";
            var count = Assert.Single(measurements.Values, value => value.Name == "kafka.consumer.messages");
            Assert.Equal(1, count.Value);
            Assert.Equal(outcome, count.Tags["outcome"]);
            Assert.Equal("stories", count.Tags["consumer.group"]);
            Assert.Equal(nameof(SprintStateChangedEvent), count.Tags["event.type"]);
            Assert.Equal(new[] { "consumer.group", "event.type", "kafka.topic", "outcome" }, count.Tags.Keys.OrderBy(key => key));
            var duration = Assert.Single(measurements.Values, value => value.Name == "kafka.consumer.process.duration");
            Assert.True(duration.Value >= 0);
            Assert.Equal(outcome, duration.Tags["outcome"]);
        }
        if (scenario is "success" or "cancelled")
            Assert.DoesNotContain(measurements.Values, value => value.Name == "kafka.consumer.errors");
        else
        {
            var error = Assert.Single(measurements.Values, value => value.Name == "kafka.consumer.errors");
            Assert.Equal(1, error.Value);
            Assert.Equal(scenario switch
            {
                "subscribe-error" => "subscribe", "consume-error" => "consume", "commit-error" => "commit", "close-error" => "close", _ => "process"
            }, error.Tags["phase"]);
        }
        if (scenario is "success" or "commit-error" or "close-error")
            Assert.Equal(3, Assert.Single(measurements.Values, value => value.Name == "kafka.consumer.stories.updated").Value);
        else
            Assert.DoesNotContain(measurements.Values, value => value.Name == "kafka.consumer.stories.updated");
        Assert.Equal(scenario is "success" or "commit-error" or "close-error" ? 1 : 0, commits);
    }

    private static async Task<int> WaitForCancellationAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("Expected cancellation.");
    }

    private static T CreateClient<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var client = DispatchProxy.Create<T, KafkaClientProxy>();
        if (client is not KafkaClientProxy proxy)
            throw new InvalidOperationException("The test client proxy was not created.");
        proxy.Handler = handler;
        return client;
    }

    public class KafkaClientProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>? Handler { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? arguments) =>
            (Handler ?? throw new InvalidOperationException("The test client has no handler."))(
                targetMethod ?? throw new InvalidOperationException("The test client has no method."), arguments);
    }

    private sealed record Measurement(string Name, double Value, Dictionary<string, object?> Tags);

    private sealed class KafkaMeasurements : IDisposable
    {
        private readonly MeterListener listener = new();
        public ConcurrentQueue<Measurement> Values { get; } = new();
        public TaskCompletionSource<bool> ProcessingRecorded { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public KafkaMeasurements(string topic)
        {
            listener.InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Meter.Name == KafkaMetrics.MeterName)
                    meterListener.EnableMeasurementEvents(instrument);
            };
            listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags, topic));
            listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags, topic));
            listener.Start();
        }

        private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags, string topic)
        {
            var labels = tags.ToArray().ToDictionary(pair => pair.Key, pair => pair.Value);
            if (!Equals(labels.GetValueOrDefault("kafka.topic"), topic))
                return;
            Values.Enqueue(new Measurement(instrument.Name, value, labels));
            if (instrument.Name == "kafka.consumer.messages")
                ProcessingRecorded.TrySetResult(true);
        }

        public void Dispose() => listener.Dispose();
    }

    [Theory]
    [InlineData("dotnet.*.count")]
    [InlineData("dotnet.gc.**")]
    public void RejectsInvalidExclusionPatterns(string pattern)
    {
        var builder = WebApplication.CreateBuilder();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Metrics:ExcludedInstruments:0"] = pattern
            })
            .Build();

        Assert.Throws<InvalidOperationException>(() => builder.Services.AddApiMetrics(configuration));
    }
}
