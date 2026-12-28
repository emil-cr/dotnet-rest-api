using org.company.business.Models;

namespace org.company.business.Services;

public interface ISprintService
{
    Task<(int ProjectId, IReadOnlyList<Sprint> Sprints)> GetByProjectKeyAsync(string projectKey, CancellationToken cancellationToken);
    Task<Sprint> GetByIdAsync(string projectKey, int id, CancellationToken cancellationToken);
    Task<Sprint> CreateAsync(string projectKey, string name, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
    Task<Sprint> UpdateAsync(string projectKey, int id, string name, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);
    Task<Sprint> UpdateStateAsync(string projectKey, int id, string state, CancellationToken cancellationToken);
    Task<Sprint> CloseAsync(string projectKey, int id, CancellationToken cancellationToken);
    Task<Sprint> ActivateAsync(string projectKey, int id, CancellationToken cancellationToken);
    Task DeleteAsync(string projectKey, int id, CancellationToken cancellationToken);
}
