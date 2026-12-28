using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface ISprintRepository
{
    Task<IReadOnlyList<SprintEntity>> GetSprintsByProjectIdAsync(int projectId, CancellationToken cancellationToken);
    Task<SprintEntity?> GetSprintByIdAsync(int projectId, int id, CancellationToken cancellationToken);
    Task<SprintEntity> AddSprintAsync(string name, DateOnly startDate, DateOnly endDate, SprintState state, int projectId, CancellationToken cancellationToken);
    Task<SprintEntity?> UpdateSprintAsync(int projectId, int id, string name, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
    Task<bool> UpdateSprintStateAsync(int projectId, int id, SprintState expectedState, SprintState state, CancellationToken cancellationToken);
    Task<(SprintEntity? Sprint, SprintActivationError Error)> ActivateSprintAsync(
        int projectId, int id, Func<SprintEntity, CancellationToken, Task> beforeSave, CancellationToken cancellationToken);
    Task<bool> DeleteSprintAsync(int projectId, int id, CancellationToken cancellationToken);
}
