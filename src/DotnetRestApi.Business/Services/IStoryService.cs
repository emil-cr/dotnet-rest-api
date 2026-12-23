using org.company.business.Models;

namespace org.company.business.Services;

public interface IStoryService
{
    Task<IReadOnlyList<Story>> GetAllAsync(CancellationToken cancellationToken);
    Task<Story> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<Story> CreateAsync(string name, string description, string status, int projectId, int? sprintId, int? storyPoints, CancellationToken cancellationToken);
    Task<Story> UpdateAsync(int id, string name, string description, string status, int projectId, int? sprintId, int? storyPoints, CancellationToken cancellationToken);
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
