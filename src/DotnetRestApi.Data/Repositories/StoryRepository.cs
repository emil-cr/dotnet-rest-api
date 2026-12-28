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

    public async Task<StoryEntity> UpdateStoryAsync(StoryEntity story, CancellationToken cancellationToken,
        StoryStatus? expectedStatus = null, bool updateSprint = false, int? expectedSprintId = null)
    {
        if (expectedStatus.HasValue && updateSprint)
            throw new ArgumentException("Status and sprint assignment must be updated separately.", nameof(updateSprint));

        if (expectedStatus.HasValue || updateSprint)
        {
            var stories = context.Stories.Where(item => item.ProjectId == story.ProjectId && item.Id == story.Id);
            var updated = expectedStatus is { } status
                ? await stories.Where(item => item.Status == status)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, story.Status), cancellationToken)
                : await stories.Where(item => item.SprintId == expectedSprintId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.SprintId, story.SprintId), cancellationToken);
            if (updated == 0)
                throw new DbUpdateConcurrencyException("The story changed or was deleted before it could be updated.");
            return story;
        }

        context.Stories.Update(story);
        context.Entry(story).Property(item => item.Status).IsModified = false;
        context.Entry(story).Property(item => item.SprintId).IsModified = false;
        await SaveStoryAsync(story.ProjectId, cancellationToken);
        return story;
    }

    public async Task<StoryEntity?> GetStoryForUpdateAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var stories = await context.Stories.FromSqlInterpolated(
            $"SELECT * FROM stories WHERE project_id = {projectId} AND id = {id} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        return stories.SingleOrDefault();
    }

    public async Task<bool> DeleteStoryAsync(int projectId, int id, CancellationToken cancellationToken) =>
        await context.Stories.Where(story => story.ProjectId == projectId && story.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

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
