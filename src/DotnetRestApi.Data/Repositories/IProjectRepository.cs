using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface IProjectRepository
{
    Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken);
    Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken);
    Task<ProjectEntity> AddProjectAsync(string name, string description, string key, CancellationToken cancellationToken);
    Task<ProjectEntity?> UpdateProjectAsync(string key, string name, string description, CancellationToken cancellationToken);
    Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken);
}
