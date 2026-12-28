using org.company.business.Models;

namespace org.company.business.Services;

public interface IStoryService
{
    Task<IReadOnlyList<Story>> GetAllAsync(string projectKey, CancellationToken cancellationToken);
    Task<IReadOnlyList<Story>> GetBySprintAsync(string projectKey, int sprintId, CancellationToken cancellationToken);
    Task<Story> GetByIdAsync(string projectKey, int id, CancellationToken cancellationToken);
    Task<Story> CreateAsync(string projectKey, string name, string description, int? storyPoints, CancellationToken cancellationToken);
    Task<Story> UpdateAsync(string projectKey, int id, string name, string description, int? storyPoints, CancellationToken cancellationToken);
    Task<Story> UpdateStatusAsync(string projectKey, int id, string status, CancellationToken cancellationToken);
    Task<Story> UpdateSprintAsync(string projectKey, int id, int? sprintId, CancellationToken cancellationToken);
    Task DeleteAsync(string projectKey, int id, CancellationToken cancellationToken);
    Task CloseSprintStoriesAsync(string projectKey, int sprintId, CancellationToken cancellationToken);
    Task MakeReadySprintStoriesAsync(string projectKey, int sprintId, CancellationToken cancellationToken);
    Task<int> CloseSprintStoriesAsync(int projectId, int sprintId, CancellationToken cancellationToken);
    Task<int> MakeReadySprintStoriesAsync(int projectId, int sprintId, CancellationToken cancellationToken);
}
