using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;

namespace org.company.business.Services;

public sealed class StoryService(
    IStoryRepository repository,
    IProjectRepository projectRepository,
    ISprintRepository sprintRepository,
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
        var projectId = await GetProjectIdAsync(projectKey, cancellationToken);
        if (await sprintRepository.GetSprintByIdAsync(projectId, sprintId, cancellationToken) is null)
        {
            throw new NotFoundException("Sprint", sprintId);
        }

        var stories = await repository.GetStoriesBySprintIdAsync(projectId, sprintId, cancellationToken);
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
            var story = await repository.UpdateStoryAsync(
                projectId, id, name, description, storyPoints, cancellationToken)
                ?? throw new NotFoundException("Story", id);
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
        var (story, error) = await repository.UpdateStorySprintAsync(projectId, id, sprintId, cancellationToken);
        switch (error)
        {
            case StorySprintAssignmentError.StoryNotFound:
                throw new NotFoundException("Story", id);
            case StorySprintAssignmentError.SprintNotFound:
                throw new InvalidStorySprintException();
            case StorySprintAssignmentError.SprintClosed:
                throw new ConflictException("Stories cannot be assigned to or unassigned from a closed sprint.");
            case StorySprintAssignmentError.AlreadyAssigned:
                throw new ConflictException("Unassign the story before assigning it to another sprint.");
            case StorySprintAssignmentError.None when story is not null:
                logger.LogInformation("Updated sprint assignment for story {StoryId}", id);
                return ToModel(story);
            default:
                throw new InvalidOperationException("The sprint assignment update returned an invalid result.");
        }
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

        if (!await repository.UpdateStoryStatusAsync(projectId, id, story.Status, targetStatus, cancellationToken))
        {
            if (await repository.GetStoryByIdAsync(projectId, id, cancellationToken) is null)
            {
                throw new NotFoundException("Story", id);
            }
            throw new ConflictException("Story status changed concurrently; retry the request.");
        }

        story.Status = targetStatus;
        logger.LogInformation("Updated status of story {StoryId}", id);
        return ToModel(story);
    }

    private async Task<int> GetProjectIdAsync(string projectKey, CancellationToken cancellationToken) =>
        (await projectRepository.GetProjectByKeyAsync(projectKey, cancellationToken)
            ?? throw new NotFoundException("Project", projectKey)).Id;

    private static StoryEntity ToEntity(string name, string description, StoryStatus status, int projectId, int? sprintId, int? storyPoints) =>
        new() { Name = name, Description = description, Status = status, ProjectId = projectId, SprintId = sprintId, StoryPoints = storyPoints };

    private static Story ToModel(StoryEntity story) =>
        new(story.Id, story.Name, story.Description, StoryStatusValues.Format(story.Status), story.ProjectId, story.SprintId, story.StoryPoints);
}
