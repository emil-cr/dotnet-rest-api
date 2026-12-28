namespace org.company.business.Messaging;

public interface ISprintClosedPublisher
{
    Task PublishAsync(SprintClosedEvent message, CancellationToken cancellationToken);
}
