using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;

namespace org.company.business.Services;

public sealed class StoryService(
    IStoryRepository repository,
    IProjectService projectService,
    ISprintService sprintService,
    ILogger<StoryService> logger) : IStoryService
{
    public async Task<IReadOnlyList<Story>> GetAllAsync(string projectKey, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var stories = await repository.GetStoriesAsync(projectId, cancellationToken);
        logger.LogInformation("Retrieved {StoryCount} stories", stories.Count);
        return stories.Select(ToModel).ToArray();
    }

    public async Task<Story> GetByIdAsync(string projectKey, int id, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var story = await repository.GetStoryByIdAsync(projectId, id, cancellationToken)
            ?? throw new NotFoundException("Story", id);
        return ToModel(story);
    }

    public async Task<IReadOnlyList<Story>> GetBySprintAsync(string projectKey, int sprintId, CancellationToken cancellationToken)
    {
        var sprint = await sprintService.GetByIdAsync(projectKey, sprintId, cancellationToken);
        var stories = await repository.GetStoriesBySprintIdAsync(sprint.ProjectId, sprintId, cancellationToken);
        logger.LogInformation("Retrieved {StoryCount} stories for sprint {SprintId}", stories.Count, sprintId);
        return stories.Select(ToModel).ToArray();
    }

    public async Task<Story> CreateAsync(
        string projectKey, string name, string description, int? storyPoints, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        try
        {
            var story = await repository.AddStoryAsync(ToEntity(name, description, StoryStatus.New, projectId, null, storyPoints), cancellationToken);
            logger.LogInformation("Created story {StoryId}", story.Id);
            return ToModel(story);
        }
        catch (StoryProjectNotFoundException exception)
        {
            throw new NotFoundException("Project", exception.ProjectId);
        }
        catch (StorySprintNotInProjectException exception)
        {
            throw new InvalidStorySprintException(exception);
        }
    }

    public async Task<Story> UpdateAsync(
        string projectKey, int id, string name, string description, int? storyPoints, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        try
        {
            var story = await repository.GetStoryByIdAsync(projectId, id, cancellationToken)
                ?? throw new NotFoundException("Story", id);
            story.Name = name;
            story.Description = description;
            story.StoryPoints = storyPoints;
            story = await repository.UpdateStoryAsync(story, cancellationToken);
            logger.LogInformation("Updated story {StoryId}", id);
            return ToModel(story);
        }
        catch (StoryProjectNotFoundException exception)
        {
            throw new NotFoundException("Project", exception.ProjectId);
        }
        catch (StorySprintNotInProjectException exception)
        {
            throw new InvalidStorySprintException(exception);
        }
    }

    public async Task DeleteAsync(string projectKey, int id, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        if (!await repository.DeleteStoryAsync(projectId, id, cancellationToken))
        {
            throw new NotFoundException("Story", id);
        }
        logger.LogInformation("Deleted story {StoryId}", id);
    }

    public async Task<Story> UpdateSprintAsync(string projectKey, int id, int? sprintId, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var story = await repository.GetStoryForUpdateAsync(projectId, id, cancellationToken)
            ?? throw new NotFoundException("Story", id);
        if (story.SprintId != sprintId)
        {
            if (story.SprintId is not null && sprintId is not null)
                throw new ConflictException("Unassign the story before assigning it to another sprint.");

            var affectedSprintId = story.SprintId ?? sprintId
                ?? throw new InvalidOperationException("A changed assignment must have an existing or target sprint.");
            Sprint sprint;
            try
            {
                sprint = await sprintService.GetByIdAsync(projectKey, affectedSprintId, cancellationToken);
            }
            catch (NotFoundException exception) when (exception.Resource == "Sprint")
            {
                throw new InvalidStorySprintException(exception);
            }
            if (sprint.State == SprintStateValues.Format(SprintState.Closed))
                throw new ConflictException("Stories cannot be assigned to or unassigned from a closed sprint.");

            var expectedSprintId = story.SprintId;
            story.SprintId = sprintId;
            try
            {
                story = await repository.UpdateStoryAsync(story, cancellationToken,
                    updateSprint: true, expectedSprintId: expectedSprintId);
            }
            catch (DbUpdateConcurrencyException exception)
            {
                throw new ConflictException("The story's sprint assignment changed concurrently.", exception);
            }
        }
        logger.LogInformation("Updated sprint assignment for story {StoryId}", id);
        return ToModel(story);
    }

    public async Task<Story> UpdateStatusAsync(string projectKey, int id, string status, CancellationToken cancellationToken)
    {
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        var story = await repository.GetStoryByIdAsync(projectId, id, cancellationToken)
            ?? throw new NotFoundException("Story", id);

        var allowed = StoryStatusValues.TryParse(status, out var targetStatus) && (story.Status, targetStatus) switch
        {
            (StoryStatus.New, StoryStatus.InPreparation) => true,
            (StoryStatus.InPreparation, StoryStatus.Ready) => true,
            (StoryStatus.Ready, StoryStatus.Development) => true,
            (StoryStatus.Development, StoryStatus.Test) => true,
            (StoryStatus.Test, StoryStatus.Completed) => true,
            _ => false
        };

        if (!allowed)
        {
            throw new ConflictException($"Cannot change story status from '{StoryStatusValues.Format(story.Status)}' to '{status}'.");
        }

        var expectedStatus = story.Status;
        story.Status = targetStatus;
        try
        {
            story = await repository.UpdateStoryAsync(story, cancellationToken, expectedStatus: expectedStatus);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConflictException("The story's status changed concurrently.", exception);
        }
        logger.LogInformation("Updated status of story {StoryId}", id);
        return ToModel(story);
    }

    public async Task CloseSprintStoriesAsync(string projectKey, int sprintId, CancellationToken cancellationToken)
    {
        var sprint = await sprintService.GetByIdAsync(projectKey, sprintId, cancellationToken);
        await CloseSprintStoriesAsync(sprint.ProjectId, sprintId, cancellationToken);
    }

    public async Task MakeReadySprintStoriesAsync(string projectKey, int sprintId, CancellationToken cancellationToken)
    {
        var sprint = await sprintService.GetByIdAsync(projectKey, sprintId, cancellationToken);
        await MakeReadySprintStoriesAsync(sprint.ProjectId, sprintId, cancellationToken);
    }

    public Task<int> CloseSprintStoriesAsync(int projectId, int sprintId, CancellationToken cancellationToken) =>
        SetSprintStoriesStatusAsync(projectId, sprintId, StoryStatus.Closed, cancellationToken);

    public Task<int> MakeReadySprintStoriesAsync(int projectId, int sprintId, CancellationToken cancellationToken) =>
        SetSprintStoriesStatusAsync(projectId, sprintId, StoryStatus.Ready, cancellationToken);

    private async Task<int> SetSprintStoriesStatusAsync(int projectId, int sprintId, StoryStatus status, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(projectId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sprintId);
        var stories = await repository.GetStoriesBySprintIdAsync(projectId, sprintId, cancellationToken);
        var updated = 0;
        foreach (var story in stories.Where(story => story.Status != status))
        {
            var expectedStatus = story.Status;
            story.Status = status;
            await repository.UpdateStoryAsync(story, cancellationToken, expectedStatus: expectedStatus);
            updated++;
        }
        logger.LogInformation("Set {StoryCount} stories to {StoryStatus} in sprint {SprintId}", updated, status, sprintId);
        return updated;
    }

    private async Task<int> GetProjectIdAsync(string projectKey, CancellationToken cancellationToken) =>
        (await projectService.GetByKeyAsync(projectKey, cancellationToken)).Id;

    private static StoryEntity ToEntity(string name, string description, StoryStatus status, int projectId, int? sprintId, int? storyPoints) =>
        new() { Name = name, Description = description, Status = status, ProjectId = projectId, SprintId = sprintId, StoryPoints = storyPoints };

    private static Story ToModel(StoryEntity story) =>
        new(story.Id, story.Name, story.Description, StoryStatusValues.Format(story.Status), story.ProjectId, story.SprintId, story.StoryPoints);
}
