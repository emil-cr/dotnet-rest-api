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

    public async Task<bool> DeleteStoryAsync(int projectId, int id, CancellationToken cancellationToken) =>
        await context.Stories.Where(story => story.ProjectId == projectId && story.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<bool> UpdateStoryStatusAsync(
        int projectId, int id, StoryStatus expectedStatus, StoryStatus status, CancellationToken cancellationToken) =>
        await context.Stories
            .Where(story => story.ProjectId == projectId && story.Id == id && story.Status == expectedStatus)
            .ExecuteUpdateAsync(setters => setters.SetProperty(story => story.Status, status), cancellationToken) > 0;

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
