using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;

namespace org.company.business.Services;

public sealed class StoryService(IStoryRepository repository, ILogger<StoryService> logger) : IStoryService
{
    public async Task<IReadOnlyList<Story>> GetAllAsync(CancellationToken cancellationToken)
    {
        var stories = await repository.GetStoriesAsync(cancellationToken);
        logger.LogInformation("Retrieved {StoryCount} stories", stories.Count);
        return stories.Select(ToModel).ToArray();
    }

    public async Task<Story> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var story = await repository.GetStoryByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Story", id);
        return ToModel(story);
    }

    public async Task<Story> CreateAsync(
        string name, string description, string status, int projectId, int? sprintId, int? storyPoints, CancellationToken cancellationToken)
    {
        try
        {
            var story = await repository.AddStoryAsync(ToEntity(name, description, status, projectId, sprintId, storyPoints), cancellationToken);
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
        int id, string name, string description, string status, int projectId, int? sprintId, int? storyPoints, CancellationToken cancellationToken)
    {
        try
        {
            var story = await repository.UpdateStoryAsync(
                id, ToEntity(name, description, status, projectId, sprintId, storyPoints), cancellationToken)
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

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteStoryAsync(id, cancellationToken))
        {
            throw new NotFoundException("Story", id);
        }
        logger.LogInformation("Deleted story {StoryId}", id);
    }

    private static StoryEntity ToEntity(string name, string description, string status, int projectId, int? sprintId, int? storyPoints) =>
        new() { Name = name, Description = description, Status = status, ProjectId = projectId, SprintId = sprintId, StoryPoints = storyPoints };

    private static Story ToModel(StoryEntity story) =>
        new(story.Id, story.Name, story.Description, story.Status, story.ProjectId, story.SprintId, story.StoryPoints);
}
