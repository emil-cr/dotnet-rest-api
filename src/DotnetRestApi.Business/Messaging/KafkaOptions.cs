namespace org.company.business.Messaging;

public sealed class KafkaOptions
{
    public string BootstrapServers { get; set; } = "";
    public string SprintClosedTopic { get; set; } = "sprint-closed";
    public string SprintClosedConsumerGroup { get; set; } = "sprint-closed-stories";
    public string SprintActivatedTopic { get; set; } = "sprint-activated";
    public string SprintActivatedConsumerGroup { get; set; } = "sprint-activated-stories";
}
