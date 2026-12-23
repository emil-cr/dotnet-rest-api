using org.company.business.Models;

namespace org.company.business.Services;

public interface ISprintService
{
    Task<IReadOnlyList<Sprint>> GetAllAsync(CancellationToken cancellationToken);
    Task<(int ProjectId, IReadOnlyList<Sprint> Sprints)> GetByProjectKeyAsync(string projectKey, CancellationToken cancellationToken);
    Task<Sprint> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<Sprint> CreateAsync(string name, DateOnly startDate, DateOnly endDate, string state, int projectId, CancellationToken cancellationToken);
    Task<Sprint> UpdateAsync(int id, string name, DateOnly startDate, DateOnly endDate, string state, int projectId, CancellationToken cancellationToken);
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
