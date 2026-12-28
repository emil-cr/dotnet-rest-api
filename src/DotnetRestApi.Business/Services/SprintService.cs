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
    public async Task<(int ProjectId, IReadOnlyList<Sprint> Sprints)> GetByProjectKeyAsync(string projectKey, CancellationToken cancellationToken)
    {
        var project = await projectRepository.GetProjectByKeyAsync(projectKey, cancellationToken)
            ?? throw new NotFoundException("Project", projectKey);

        var sprints = await repository.GetSprintsByProjectIdAsync(project.Id, cancellationToken);
        logger.LogInformation("Retrieved {SprintCount} sprints for project {ProjectId}", sprints.Count, project.Id);
        return (project.Id, sprints.Select(ToModel).ToArray());
    }

    public async Task<Sprint> GetByIdAsync(string projectKey, int id, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var sprint = await repository.GetSprintByIdAsync(projectId, id, cancellationToken)
            ?? throw new NotFoundException("Sprint", id);
        logger.LogInformation("Retrieved sprint {SprintId}", id);
        return ToModel(sprint);
    }

    public async Task<Sprint> CreateAsync(
        string projectKey, string name, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        try
        {
            var sprint = await repository.AddSprintAsync(name, startDate, endDate, SprintState.New, projectId, cancellationToken);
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
        string projectKey, int id, string name, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        try
        {
            var sprint = await repository.UpdateSprintAsync(projectId, id, name, startDate, endDate, cancellationToken)
                ?? throw new NotFoundException("Sprint", id);
            logger.LogInformation("Updated sprint {SprintId}", id);
            return ToModel(sprint);
        }
        catch (DuplicateSprintNameException exception)
        {
            throw new ConflictException("A sprint with the same name already exists in this project.", exception);
        }
    }

    public async Task<Sprint> UpdateStateAsync(string projectKey, int id, string state, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var sprint = await repository.GetSprintByIdAsync(projectId, id, cancellationToken)
            ?? throw new NotFoundException("Sprint", id);

        if (!SprintStateValues.TryParse(state, out var targetState)
            || (sprint.State, targetState) is not ((SprintState.New, SprintState.Active) or (SprintState.Active, SprintState.Closed)))
        {
            throw new ConflictException($"Cannot change sprint state from '{SprintStateValues.Format(sprint.State)}' to '{state}'.");
        }

        if (!await repository.UpdateSprintStateAsync(projectId, id, sprint.State, targetState, cancellationToken))
        {
            if (await repository.GetSprintByIdAsync(projectId, id, cancellationToken) is null)
            {
                throw new NotFoundException("Sprint", id);
            }
            throw new ConflictException("Sprint state changed concurrently; retry the request.");
        }

        sprint.State = targetState;
        logger.LogInformation("Updated state of sprint {SprintId}", id);
        return ToModel(sprint);
    }

    public Task<Sprint> CloseAsync(string projectKey, int id, CancellationToken cancellationToken) =>
        UpdateStateAsync(projectKey, id, SprintStateValues.Format(SprintState.Closed), cancellationToken);

    public async Task DeleteAsync(string projectKey, int id, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        try
        {
            if (!await repository.DeleteSprintAsync(projectId, id, cancellationToken))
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

    private async Task<int> GetProjectIdAsync(string projectKey, CancellationToken cancellationToken) =>
        (await projectRepository.GetProjectByKeyAsync(projectKey, cancellationToken)
            ?? throw new NotFoundException("Project", projectKey)).Id;

    private static Sprint ToModel(SprintEntity sprint) =>
        new(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate, SprintStateValues.Format(sprint.State), sprint.ProjectId);
}
