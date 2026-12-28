using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Messaging;
using org.company.business.Models;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;

namespace org.company.business.Services;

public sealed class SprintService(
    ISprintRepository repository,
    IProjectRepository projectRepository,
    IStoryRepository storyRepository,
    ISprintClosedPublisher publisher,
    ISprintActivatedPublisher activatedPublisher,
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
        if (state == SprintStateValues.Format(SprintState.Closed))
        {
            return await CloseAsync(projectKey, id, cancellationToken);
        }

        if (state == SprintStateValues.Format(SprintState.Active))
        {
            return await ActivateAsync(projectKey, id, cancellationToken);
        }
        var sprint = await GetByIdAsync(projectKey, id, cancellationToken);
        throw new ConflictException($"Cannot change sprint state from '{sprint.State}' to '{state}'.");
    }

    public async Task<Sprint> ActivateAsync(string projectKey, int id, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var (sprint, error) = await repository.ActivateSprintAsync(projectId, id,
            (item, token) => activatedPublisher.PublishAsync(
                new SprintActivatedEvent(Guid.NewGuid(), item.Id, item.ProjectId, DateTimeOffset.UtcNow), token),
            cancellationToken);
        switch (error)
        {
            case SprintActivationError.ProjectNotFound:
                throw new NotFoundException("Project", projectKey);
            case SprintActivationError.SprintNotFound:
                throw new NotFoundException("Sprint", id);
            case SprintActivationError.SprintNotNew:
                throw new ConflictException("Only a New sprint can be activated.");
            case SprintActivationError.ActiveSprintExists:
                throw new ConflictException("This project already has an Active sprint.");
            case SprintActivationError.None when sprint is not null:
                logger.LogInformation("Activated sprint {SprintId}", id);
                return ToModel(sprint);
            default:
                throw new InvalidOperationException("The sprint activation returned an invalid result.");
        }
    }

    public async Task<Sprint> CloseAsync(string projectKey, int id, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var sprint = await repository.GetSprintByIdAsync(projectId, id, cancellationToken)
            ?? throw new NotFoundException("Sprint", id);
        if (sprint.State != SprintState.Active)
        {
            throw new ConflictException("Only an Active sprint can be closed.");
        }

        var stories = await storyRepository.GetStoriesAsync(projectId, cancellationToken);
        if (stories.Any(story => story.SprintId == id && story.Status != StoryStatus.Completed))
        {
            throw new ConflictException("All stories in the sprint must be Completed before it can be closed.");
        }

        await publisher.PublishAsync(new SprintClosedEvent(
            Guid.NewGuid(), id, projectId, DateTimeOffset.UtcNow), cancellationToken);
        return await SaveStateAsync(sprint, SprintState.Closed, cancellationToken);
    }

    private async Task<Sprint> SaveStateAsync(SprintEntity sprint, SprintState targetState, CancellationToken cancellationToken)
    {
        if (!await repository.UpdateSprintStateAsync(sprint.ProjectId, sprint.Id, sprint.State, targetState, cancellationToken))
        {
            if (await repository.GetSprintByIdAsync(sprint.ProjectId, sprint.Id, cancellationToken) is null)
            {
                throw new NotFoundException("Sprint", sprint.Id);
            }
            throw new ConflictException("Sprint state changed concurrently; retry the request.");
        }

        sprint.State = targetState;
        logger.LogInformation("Updated state of sprint {SprintId}", sprint.Id);
        return ToModel(sprint);
    }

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
