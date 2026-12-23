using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface IStoryRepository
{
    Task<IReadOnlyList<StoryEntity>> GetStoriesAsync(CancellationToken cancellationToken);
    Task<StoryEntity?> GetStoryByIdAsync(int id, CancellationToken cancellationToken);
    Task<StoryEntity> AddStoryAsync(StoryEntity story, CancellationToken cancellationToken);
    Task<StoryEntity?> UpdateStoryAsync(int id, StoryEntity story, CancellationToken cancellationToken);
    Task<bool> DeleteStoryAsync(int id, CancellationToken cancellationToken);
}
