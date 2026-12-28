using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using org.company.business.Messaging;
using org.company.business.Services;
using org.company.data;

namespace org.company.business;

public static class BusinessRegistration
{
    public static IServiceCollection AddBusinessServices(this IServiceCollection services, string connectionString)
    {
        services.AddDataAccess(connectionString);
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<ISprintService, SprintService>();
        services.AddScoped<IStoryService, StoryService>();

        return services;
    }

    public static IServiceCollection AddSprintStateChangedPublishing(this IServiceCollection services, IConfiguration configuration)
    {
        AddKafkaProducer(services, configuration);
        services.AddOptions<KafkaOptions>()
            .Validate(options => IsValidTopic(options.SprintStateChangedTopic),
                "Kafka:SprintStateChangedTopic must be a valid Kafka topic name.")
            .ValidateOnStart();
        services.AddSingleton<ISprintStateChangedPublisher, KafkaSprintStateChangedPublisher>();
        return services;
    }

    private static bool IsValidTopic(string topic) =>
        !string.IsNullOrWhiteSpace(topic) && topic.Length <= 249 && topic is not ("." or "..")
        && topic.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-');

    private static void AddKafkaProducer(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton<KafkaMetrics>();
        services.AddOptions<KafkaOptions>()
            .Bind(configuration.GetSection("Kafka"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.BootstrapServers), "Kafka:BootstrapServers is required.")
            .ValidateOnStart();
        services.TryAddSingleton<IProducer<string, string>>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<KafkaOptions>>().Value;
            return new ProducerBuilder<string, string>(new ProducerConfig
            {
                BootstrapServers = options.BootstrapServers,
                EnableIdempotence = true,
                Acks = Acks.All,
                MessageTimeoutMs = 10000
            }).Build();
        });
    }

    public static IServiceCollection AddSprintStateChangedListening(this IServiceCollection services)
    {
        services.TryAddSingleton<KafkaMetrics>();
        services.AddOptions<KafkaOptions>()
            .Validate(options => !string.IsNullOrWhiteSpace(options.SprintStateChangedConsumerGroup),
                "Kafka:SprintStateChangedConsumerGroup is required.")
            .ValidateOnStart();
        services.AddSingleton<IConsumer<string, string>>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<KafkaOptions>>().Value;
            return CreateConsumer(options.BootstrapServers, options.SprintStateChangedConsumerGroup);
        });
        services.AddHostedService<KafkaSprintStateChangedConsumer>();
        return services;
    }

    private static IConsumer<string, string> CreateConsumer(string bootstrapServers, string group) =>
        new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = bootstrapServers,
            GroupId = group,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            AllowAutoCreateTopics = true,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false
        }).Build();

    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }
}