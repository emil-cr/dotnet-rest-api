using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using org.company.data.Entities;
using org.company.data.Exceptions;

namespace org.company.data.Repositories;

public sealed class StoryRepository(CatalogDbContext context, ILogger<StoryRepository> logger) : IStoryRepository
{
    public async Task<IReadOnlyList<StoryEntity>> GetStoriesAsync(int projectId, CancellationToken cancellationToken)
    {
        var stories = await context.Stories.AsNoTracking().Where(story => story.ProjectId == projectId)
            .OrderBy(story => story.Id).ToListAsync(cancellationToken);
        logger.LogDebug("PostgreSQL returned {StoryCount} stories", stories.Count);
        return stories;
    }

    public async Task<StoryEntity?> GetStoryByIdAsync(int projectId, int id, CancellationToken cancellationToken) =>
        await context.Stories.AsNoTracking().SingleOrDefaultAsync(story => story.ProjectId == projectId && story.Id == id, cancellationToken);

    public async Task<IReadOnlyList<StoryEntity>> GetStoriesBySprintIdAsync(
        int projectId, int sprintId, CancellationToken cancellationToken)
    {
        var stories = await context.Stories.AsNoTracking()
            .Where(story => story.ProjectId == projectId && story.SprintId == sprintId)
            .OrderBy(story => story.Id).ToListAsync(cancellationToken);
        logger.LogDebug("PostgreSQL returned {StoryCount} stories for sprint {SprintId}", stories.Count, sprintId);
        return stories;
    }

    public async Task<StoryEntity> AddStoryAsync(StoryEntity story, CancellationToken cancellationToken)
    {
        context.Stories.Add(story);
        await SaveStoryAsync(story.ProjectId, cancellationToken);
        return story;
    }

    public async Task<StoryEntity?> UpdateStoryAsync(
        int projectId, int id, string name, string description, int? storyPoints, CancellationToken cancellationToken)
    {
        var existing = await context.Stories.SingleOrDefaultAsync(item => item.ProjectId == projectId && item.Id == id, cancellationToken);
        if (existing is null)
        {
            return null;
        }

        existing.Name = name;
        existing.Description = description;
        existing.StoryPoints = storyPoints;
        await SaveStoryAsync(existing.ProjectId, cancellationToken);
        return existing;
    }

    public async Task<(StoryEntity? Story, StorySprintAssignmentError Error)> UpdateStorySprintAsync(
        int projectId, int id, int? sprintId, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Serialize assignment changes with each other and with sprint closure.
        var stories = await context.Stories.FromSqlInterpolated(
            $"SELECT * FROM stories WHERE project_id = {projectId} AND id = {id} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var story = stories.SingleOrDefault();
        if (story is null)
        {
            return (null, StorySprintAssignmentError.StoryNotFound);
        }

        if (story.SprintId == sprintId)
        {
            return (story, StorySprintAssignmentError.None);
        }

        if (story.SprintId is not null && sprintId is not null)
        {
            return (null, StorySprintAssignmentError.AlreadyAssigned);
        }

        var affectedSprintId = story.SprintId ?? sprintId!.Value;
        var sprints = await context.Sprints.FromSqlInterpolated(
            $"SELECT * FROM \"Sprints\" WHERE \"ProjectId\" = {projectId} AND \"Id\" = {affectedSprintId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var sprint = sprints.SingleOrDefault();
        if (sprint is null)
        {
            return (null, StorySprintAssignmentError.SprintNotFound);
        }
        if (sprint.State == SprintState.Closed)
        {
            return (null, StorySprintAssignmentError.SprintClosed);
        }

        story.SprintId = sprintId;
        await SaveStoryAsync(projectId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (story, StorySprintAssignmentError.None);
    }

    public async Task<bool> DeleteStoryAsync(int projectId, int id, CancellationToken cancellationToken) =>
        await context.Stories.Where(story => story.ProjectId == projectId && story.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<bool> UpdateStoryStatusAsync(
        int projectId, int id, StoryStatus expectedStatus, StoryStatus status, CancellationToken cancellationToken) =>
        await context.Stories
            .Where(story => story.ProjectId == projectId && story.Id == id && story.Status == expectedStatus)
            .ExecuteUpdateAsync(setters => setters.SetProperty(story => story.Status, status), cancellationToken) > 0;

    public Task<int> CloseStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken) =>
        SetStoriesStatusBySprintIdAsync(projectId, sprintId, StoryStatus.Closed, cancellationToken);

    public Task<int> ReadyStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken) =>
        SetStoriesStatusBySprintIdAsync(projectId, sprintId, StoryStatus.Ready, cancellationToken);

    private Task<int> SetStoriesStatusBySprintIdAsync(int projectId, int sprintId, StoryStatus status, CancellationToken cancellationToken) =>
        context.Stories
            .Where(story => story.ProjectId == projectId && story.SprintId == sprintId && story.Status != status)
            .ExecuteUpdateAsync(setters => setters.SetProperty(story => story.Status, status), cancellationToken);

    private async Task SaveStoryAsync(int projectId, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation,
                ConstraintName: CatalogDbContext.StoryProjectForeignKey
            })
        {
            throw new StoryProjectNotFoundException(projectId, exception);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation,
                ConstraintName: CatalogDbContext.StorySprintForeignKey
            })
        {
            throw new StorySprintNotInProjectException(exception);
        }
    }
}
