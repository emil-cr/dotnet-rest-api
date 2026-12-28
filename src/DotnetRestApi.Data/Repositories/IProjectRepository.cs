using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface IProjectRepository
{
    Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken);
    Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken);
    Task<bool> ProjectNameExistsAsync(string name, int? excludedProjectId, CancellationToken cancellationToken);
    Task<bool> ProjectKeyExistsAsync(string key, CancellationToken cancellationToken);
    Task<bool> ProjectHasSprintsAsync(int projectId, CancellationToken cancellationToken);
    Task<bool> ProjectHasStoriesAsync(int projectId, CancellationToken cancellationToken);
    Task<ProjectEntity> AddProjectAsync(ProjectEntity project, CancellationToken cancellationToken);
    Task<ProjectEntity> UpdateProjectAsync(ProjectEntity project, CancellationToken cancellationToken);
    Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken);
}
