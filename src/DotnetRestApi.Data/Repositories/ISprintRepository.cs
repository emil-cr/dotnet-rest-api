using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface ISprintRepository
{
    Task<IReadOnlyList<SprintEntity>> GetSprintsByProjectIdAsync(int projectId, CancellationToken cancellationToken);
    Task<SprintEntity?> GetSprintByIdAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<SprintEntity> AddSprintAsync(SprintEntity sprint, CancellationToken cancellationToken);
    Task<SprintEntity> UpdateSprintAsync(SprintEntity sprint, CancellationToken cancellationToken, bool updateState = false);
    Task<bool> SprintHasStoriesAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<SprintEntity?> GetSprintForUpdateAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<bool> HasActiveSprintAsync(int projectId, CancellationToken cancellationToken);
    Task<bool> DeleteSprintAsync(int projectId, int id, CancellationToken cancellationToken);
}
