using Confluent.Kafka;
using org.company.business.Messaging;
using org.company.data.Entities;
using org.company.data.Repositories;

namespace org.company.tests;

internal sealed class TestSprintStateChangedPublisher : ISprintStateChangedPublisher
{
    public List<SprintStateChangedEvent> Messages { get; } = [];
    public Func<SprintStateChangedEvent, Task>? BeforePublish { get; set; }
    public bool Fail { get; set; }

    public async Task PublishAsync(SprintStateChangedEvent message, CancellationToken cancellationToken)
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
    public Task<StoryEntity> UpdateStoryAsync(StoryEntity story, CancellationToken cancellationToken,
        StoryStatus? expectedStatus = null, bool updateSprint = false, int? expectedSprintId = null) => throw new NotSupportedException();
    public Task<StoryEntity?> GetStoryForUpdateAsync(int projectId, int id, CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<bool> DeleteStoryAsync(int projectId, int id, CancellationToken cancellationToken) => throw new NotSupportedException();
}
