using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;

namespace org.company.business.Services;

public sealed class ProjectService(IProjectRepository repository, ILogger<ProjectService> logger) : IProjectService
{
    public async Task<IReadOnlyList<Project>> GetAllAsync(CancellationToken cancellationToken)
    {
        var projects = await repository.GetProjectsAsync(cancellationToken);
        logger.LogInformation("Retrieved {ProjectCount} projects", projects.Count);
        return projects.Select(ToModel).ToArray();
    }

    public async Task<Project> GetByKeyAsync(string key, CancellationToken cancellationToken)
    {
        var project = await repository.GetProjectByKeyAsync(key, cancellationToken)
            ?? throw new NotFoundException("Project", key);
        logger.LogInformation("Retrieved project {ProjectId}", project.Id);
        return ToModel(project);
    }

    public async Task<Project> CreateAsync(string name, string description, string key, CancellationToken cancellationToken)
    {
        try
        {
            var project = await repository.AddProjectAsync(name, description, key, cancellationToken);
            logger.LogInformation("Created project {ProjectId}", project.Id);
            return ToModel(project);
        }
        catch (DuplicateProjectNameException exception)
        {
            throw new ConflictException("A project with the same name already exists.", exception);
        }
        catch (DuplicateProjectKeyException exception)
        {
            throw new ConflictException("A project with the same key already exists.", exception);
        }
    }

    public async Task<Project> UpdateAsync(string key, string name, string description, CancellationToken cancellationToken)
    {
        try
        {
            var project = await repository.UpdateProjectAsync(key, name, description, cancellationToken)
                ?? throw new NotFoundException("Project", key);
            logger.LogInformation("Updated project {ProjectId}", project.Id);
            return ToModel(project);
        }
        catch (DuplicateProjectNameException exception)
        {
            throw new ConflictException("A project with the same name already exists.", exception);
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            if (!await repository.DeleteProjectAsync(key, cancellationToken))
            {
                throw new NotFoundException("Project", key);
            }
        }
        catch (ProjectHasSprintsException exception)
        {
            throw new ConflictException("A project with sprints cannot be deleted.", exception);
        }
        catch (ProjectHasStoriesException exception)
        {
            throw new ConflictException("A project with stories cannot be deleted.", exception);
        }

        logger.LogInformation("Deleted project {ProjectKey}", key);
    }

    private static Project ToModel(ProjectEntity project) =>
        new(project.Id, project.Key, project.Name, project.Description, project.CreatedAt);
}
