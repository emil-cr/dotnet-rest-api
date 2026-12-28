namespace org.company.business.Messaging;

public interface ISprintActivatedPublisher
{
    Task PublishAsync(SprintActivatedEvent message, CancellationToken cancellationToken);
}
