using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;

namespace org.company.business.Services;

public sealed class SprintService(
    ISprintRepository repository,
    IProjectRepository projectRepository,
    ILogger<SprintService> logger) : ISprintService
{
    public async Task<IReadOnlyList<Sprint>> GetAllAsync(CancellationToken cancellationToken)
    {
        var sprints = await repository.GetSprintsAsync(cancellationToken);
        logger.LogInformation("Retrieved {SprintCount} sprints", sprints.Count);
        return sprints.Select(ToModel).ToArray();
    }

    public async Task<(int ProjectId, IReadOnlyList<Sprint> Sprints)> GetByProjectKeyAsync(string projectKey, CancellationToken cancellationToken)
    {
        var project = await projectRepository.GetProjectByKeyAsync(projectKey, cancellationToken)
            ?? throw new NotFoundException("Project", projectKey);

        var sprints = await repository.GetSprintsByProjectIdAsync(project.Id, cancellationToken);
        logger.LogInformation("Retrieved {SprintCount} sprints for project {ProjectId}", sprints.Count, project.Id);
        return (project.Id, sprints.Select(ToModel).ToArray());
    }

    public async Task<Sprint> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var sprint = await repository.GetSprintByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Sprint", id);
        logger.LogInformation("Retrieved sprint {SprintId}", id);
        return ToModel(sprint);
    }

    public async Task<Sprint> CreateAsync(
        string name, DateOnly startDate, DateOnly endDate, string state, int projectId, CancellationToken cancellationToken)
    {
        try
        {
            var sprint = await repository.AddSprintAsync(name, startDate, endDate, state, projectId, cancellationToken);
            logger.LogInformation("Created sprint {SprintId}", sprint.Id);
            return ToModel(sprint);
        }
        catch (DuplicateSprintNameException exception)
        {
            throw new ConflictException("A sprint with the same name already exists in this project.", exception);
        }
        catch (SprintProjectNotFoundException exception)
        {
            throw new NotFoundException("Project", exception.ProjectId);
        }
    }

    public async Task<Sprint> UpdateAsync(
        int id, string name, DateOnly startDate, DateOnly endDate, string state, int projectId, CancellationToken cancellationToken)
    {
        try
        {
            var sprint = await repository.UpdateSprintAsync(id, name, startDate, endDate, state, projectId, cancellationToken)
                ?? throw new NotFoundException("Sprint", id);
            logger.LogInformation("Updated sprint {SprintId}", id);
            return ToModel(sprint);
        }
        catch (DuplicateSprintNameException exception)
        {
            throw new ConflictException("A sprint with the same name already exists in this project.", exception);
        }
        catch (SprintProjectNotFoundException exception)
        {
            throw new NotFoundException("Project", exception.ProjectId);
        }
        catch (SprintHasStoriesException exception)
        {
            throw new ConflictException("A sprint with stories cannot be moved to another project.", exception);
        }
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            if (!await repository.DeleteSprintAsync(id, cancellationToken))
            {
                throw new NotFoundException("Sprint", id);
            }
        }
        catch (SprintHasStoriesException exception)
        {
            throw new ConflictException("A sprint with stories cannot be deleted.", exception);
        }

        logger.LogInformation("Deleted sprint {SprintId}", id);
    }

    private static Sprint ToModel(SprintEntity sprint) =>
        new(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate, sprint.State, sprint.ProjectId);
}
