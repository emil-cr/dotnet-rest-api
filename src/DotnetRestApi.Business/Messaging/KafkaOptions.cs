namespace org.company.business.Messaging;

public sealed class KafkaOptions
{
    public string BootstrapServers { get; set; } = "";
    public string SprintStateChangedTopic { get; set; } = "sprint-state-changed";
    public string SprintStateChangedConsumerGroup { get; set; } = "sprint-state-changed-stories";
}
