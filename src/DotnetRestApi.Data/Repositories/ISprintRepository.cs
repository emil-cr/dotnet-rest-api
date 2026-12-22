using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface ISprintRepository
{
    Task<IReadOnlyList<SprintEntity>> GetSprintsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SprintEntity>> GetSprintsByProjectIdAsync(int projectId, CancellationToken cancellationToken);
    Task<SprintEntity?> GetSprintByIdAsync(int id, CancellationToken cancellationToken);
    Task<SprintEntity> AddSprintAsync(string name, DateOnly startDate, DateOnly endDate, string state, int projectId, CancellationToken cancellationToken);
    Task<SprintEntity?> UpdateSprintAsync(int id, string name, DateOnly startDate, DateOnly endDate, string state, int projectId, CancellationToken cancellationToken);
    Task<bool> DeleteSprintAsync(int id, CancellationToken cancellationToken);
}
