using org.company.business.Models;

namespace org.company.business.Services;

public interface IProjectService
{
    Task<IReadOnlyList<Project>> GetAllAsync(CancellationToken cancellationToken);
    Task<Project> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<Project> CreateAsync(string name, string description, string key, CancellationToken cancellationToken);
    Task<Project> UpdateAsync(int id, string name, string description, CancellationToken cancellationToken);
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
