using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface IStoryRepository
{
    Task<IReadOnlyList<StoryEntity>> GetStoriesAsync(int projectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<StoryEntity>> GetStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken);
    Task<StoryEntity?> GetStoryByIdAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<StoryEntity> AddStoryAsync(StoryEntity story, CancellationToken cancellationToken);
    Task<StoryEntity> UpdateStoryAsync(StoryEntity story, CancellationToken cancellationToken,
        StoryStatus? expectedStatus = null, bool updateSprint = false, int? expectedSprintId = null);
    Task<StoryEntity?> GetStoryForUpdateAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<bool> DeleteStoryAsync(int projectId, int id, CancellationToken cancellationToken);
}
