namespace org.company.business.Messaging;

public interface ISprintStateChangedPublisher
{
    Task PublishAsync(SprintStateChangedEvent message, CancellationToken cancellationToken);
}
