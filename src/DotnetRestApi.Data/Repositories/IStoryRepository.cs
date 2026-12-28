using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface IStoryRepository
{
    Task<IReadOnlyList<StoryEntity>> GetStoriesAsync(int projectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<StoryEntity>> GetStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken);
    Task<StoryEntity?> GetStoryByIdAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<StoryEntity> AddStoryAsync(StoryEntity story, CancellationToken cancellationToken);
    Task<StoryEntity?> UpdateStoryAsync(int projectId, int id, string name, string description, int? storyPoints, CancellationToken cancellationToken);
    Task<(StoryEntity? Story, StorySprintAssignmentError Error)> UpdateStorySprintAsync(int projectId, int id, int? sprintId, CancellationToken cancellationToken);
    Task<bool> UpdateStoryStatusAsync(int projectId, int id, StoryStatus expectedStatus, StoryStatus status, CancellationToken cancellationToken);
    Task<int> CloseStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken);
    Task<int> ReadyStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken);
    Task<bool> DeleteStoryAsync(int projectId, int id, CancellationToken cancellationToken);
}
