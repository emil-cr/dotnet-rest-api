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
    IProjectService projectService,
    IStoryRepository storyRepository,
    ISprintStateChangedPublisher publisher,
    ILogger<SprintService> logger) : ISprintService
{
    public async Task<(int ProjectId, IReadOnlyList<Sprint> Sprints)> GetByProjectKeyAsync(string projectKey, CancellationToken cancellationToken)
    {
        var project = await projectService.GetByKeyAsync(projectKey, cancellationToken);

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
            var entity = new SprintEntity
            {
                Name = name,
                StartDate = startDate,
                EndDate = endDate,
                State = SprintState.New,
                ProjectId = projectId
            };
            var sprint = await repository.AddSprintAsync(entity, cancellationToken);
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
            var sprint = await repository.GetSprintByIdAsync(projectId, id, cancellationToken)
                ?? throw new NotFoundException("Sprint", id);
            sprint.Name = name;
            sprint.StartDate = startDate;
            sprint.EndDate = endDate;
            sprint = await repository.UpdateSprintAsync(sprint, cancellationToken);
            logger.LogInformation("Updated sprint {SprintId}", id);
            return ToModel(sprint);
        }
        catch (DuplicateSprintNameException exception)
        {
            throw new ConflictException("A sprint with the same name already exists in this project.", exception);
        }
    }

    public async Task<Sprint> ActivateAsync(string projectKey, int id, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var sprint = await repository.GetSprintForUpdateAsync(projectId, id, cancellationToken)
            ?? throw new NotFoundException("Sprint", id);

        if (sprint.State != SprintState.New)
            throw new ConflictException("Only a New sprint can be activated.");

        if (await repository.HasActiveSprintAsync(projectId, cancellationToken))
            throw new ConflictException("This project already has an Active sprint.");

        await publisher.PublishAsync(new SprintStateChangedEvent(
            Guid.NewGuid(), sprint.Id, sprint.ProjectId, sprint.State, SprintState.Active, DateTimeOffset.UtcNow), cancellationToken);

        sprint.State = SprintState.Active;
        sprint = await repository.UpdateSprintAsync(sprint, cancellationToken, updateState: true);
        logger.LogInformation("Activated sprint {SprintId}", id);
        return ToModel(sprint);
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

        await publisher.PublishAsync(new SprintStateChangedEvent(
            Guid.NewGuid(), id, projectId, sprint.State, SprintState.Closed, DateTimeOffset.UtcNow), cancellationToken);

        sprint.State = SprintState.Closed;
        sprint = await repository.UpdateSprintAsync(sprint, cancellationToken, updateState: true);
        logger.LogInformation("Closed sprint {SprintId}", id);
        return ToModel(sprint);
    }

    public async Task DeleteAsync(string projectKey, int id, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        if (await repository.GetSprintByIdAsync(projectId, id, cancellationToken) is null)
        {
            throw new NotFoundException("Sprint", id);
        }
        if (await repository.SprintHasStoriesAsync(projectId, id, cancellationToken))
            throw new ConflictException("A sprint with stories cannot be deleted.");

        if (!await repository.DeleteSprintAsync(projectId, id, cancellationToken))
        {
            throw new NotFoundException("Sprint", id);
        }

        logger.LogInformation("Deleted sprint {SprintId}", id);
    }

    private async Task<int> GetProjectIdAsync(string projectKey, CancellationToken cancellationToken) =>
        (await projectService.GetByKeyAsync(projectKey, cancellationToken)).Id;

    private static Sprint ToModel(SprintEntity sprint) =>
        new(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate, SprintStateValues.Format(sprint.State), sprint.ProjectId);
}
