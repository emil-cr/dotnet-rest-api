using Confluent.Kafka;
using org.company.business.Messaging;
using org.company.data.Entities;
using org.company.data.Repositories;

namespace org.company.tests;

internal sealed class TestSprintClosedPublisher : ISprintClosedPublisher
{
    public List<SprintClosedEvent> Messages { get; } = [];
    public Func<SprintClosedEvent, Task>? BeforePublish { get; set; }
    public bool Fail { get; set; }

    public async Task PublishAsync(SprintClosedEvent message, CancellationToken cancellationToken)
    {
        if (BeforePublish is not null)
        {
            await BeforePublish(message);
        }
        if (Fail)
        {
            throw new KafkaException(new Error(ErrorCode.Local_MsgTimedOut));
        }
        Messages.Add(message);
    }
}

internal sealed class SprintStoryStore : IStoryRepository
{
    public List<StoryEntity> Stories { get; } = [];

    public Task<IReadOnlyList<StoryEntity>> GetStoriesAsync(int projectId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StoryEntity>>(Stories.Where(story => story.ProjectId == projectId).ToArray());

    public Task<StoryEntity?> GetStoryByIdAsync(int projectId, int id, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<StoryEntity>> GetStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StoryEntity>>(Stories.Where(story => story.ProjectId == projectId && story.SprintId == sprintId)
            .OrderBy(story => story.Id).ToArray());
    public Task<StoryEntity> AddStoryAsync(StoryEntity story, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<StoryEntity?> UpdateStoryAsync(int projectId, int id, string name, string description, int? storyPoints, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<(StoryEntity? Story, StorySprintAssignmentError Error)> UpdateStorySprintAsync(int projectId, int id, int? sprintId, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<bool> UpdateStoryStatusAsync(int projectId, int id, StoryStatus expectedStatus, StoryStatus status, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<bool> DeleteStoryAsync(int projectId, int id, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<int> CloseStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<int> ReadyStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken) => throw new NotSupportedException();
}

internal sealed class TestSprintActivatedPublisher : ISprintActivatedPublisher
{
    public List<SprintActivatedEvent> Messages { get; } = [];
    public Func<SprintActivatedEvent, Task>? BeforePublish { get; set; }
    public bool Fail { get; set; }

    public async Task PublishAsync(SprintActivatedEvent message, CancellationToken cancellationToken)
    {
        if (BeforePublish is not null)
        {
            await BeforePublish(message);
        }
        if (Fail)
        {
            throw new KafkaException(new Error(ErrorCode.Local_MsgTimedOut));
        }
        Messages.Add(message);
    }
}
