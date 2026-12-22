using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Readers;
using org.company.data.Writers;

namespace org.company.business.Services;

public sealed class ProjectService(ICatalogReader reader, ICatalogWriter writer, ILogger<ProjectService> logger) : IProjectService
{
    public async Task<IReadOnlyList<Project>> GetAllAsync(CancellationToken cancellationToken)
    {
        var projects = await reader.GetProjectsAsync(cancellationToken);
        logger.LogInformation("Retrieved {ProjectCount} projects", projects.Count);
        return projects.Select(ToModel).ToArray();
    }

    public async Task<Project> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var project = await reader.GetProjectByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Project", id);
        logger.LogInformation("Retrieved project {ProjectId}", id);
        return ToModel(project);
    }

    public async Task<Project> CreateAsync(string name, string description, CancellationToken cancellationToken)
    {
        try
        {
            var project = await writer.AddProjectAsync(name, description, cancellationToken);
            logger.LogInformation("Created project {ProjectId}", project.Id);
            return ToModel(project);
        }
        catch (DuplicateProjectNameException exception)
        {
            throw new ConflictException("A project with the same name already exists.", exception);
        }
    }

    public async Task<Project> UpdateAsync(int id, string name, string description, CancellationToken cancellationToken)
    {
        try
        {
            var project = await writer.UpdateProjectAsync(id, name, description, cancellationToken)
                ?? throw new NotFoundException("Project", id);
            logger.LogInformation("Updated project {ProjectId}", id);
            return ToModel(project);
        }
        catch (DuplicateProjectNameException exception)
        {
            throw new ConflictException("A project with the same name already exists.", exception);
        }
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (!await writer.DeleteProjectAsync(id, cancellationToken))
        {
            throw new NotFoundException("Project", id);
        }

        logger.LogInformation("Deleted project {ProjectId}", id);
    }

    private static Project ToModel(ProjectEntity project) =>
        new(project.Id, project.Name, project.Description, project.CreatedAt);
}
