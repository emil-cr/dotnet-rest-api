using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using org.company.data.Entities;
using org.company.data.Exceptions;

namespace org.company.data.Repositories;

public sealed class SprintRepository(CatalogDbContext context, ILogger<SprintRepository> logger) : ISprintRepository
{
    public async Task<IReadOnlyList<SprintEntity>> GetSprintsByProjectIdAsync(int projectId, CancellationToken cancellationToken)
    {
        var sprints = await context.Sprints.AsNoTracking()
            .Where(sprint => sprint.ProjectId == projectId)
            .OrderBy(sprint => sprint.Id)
            .ToListAsync(cancellationToken);
        return sprints;
    }

    public async Task<SprintEntity?> GetSprintByIdAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var sprint = await context.Sprints.AsNoTracking()
            .SingleOrDefaultAsync(sprint => sprint.ProjectId == projectId && sprint.Id == id, cancellationToken);
        logger.LogDebug("PostgreSQL sprint lookup for {SprintId} completed with Found={Found}", id, sprint is not null);
        return sprint;
    }

    public async Task<SprintEntity> AddSprintAsync(SprintEntity sprint, CancellationToken cancellationToken)
    {
        context.Sprints.Add(sprint);
        await SaveSprintChangesAsync(sprint.ProjectId, cancellationToken);
        logger.LogDebug("Inserted sprint {SprintId} into PostgreSQL", sprint.Id);
        return sprint;
    }

    public async Task<SprintEntity> UpdateSprintAsync(SprintEntity sprint, CancellationToken cancellationToken, bool updateState = false)
    {
        context.Sprints.Update(sprint);
        context.Entry(sprint).Property(item => item.State).IsModified = updateState;
        await SaveSprintChangesAsync(sprint.ProjectId, cancellationToken);
        logger.LogDebug("Updated sprint {SprintId} in PostgreSQL", sprint.Id);
        return sprint;
    }

    public async Task<SprintEntity?> GetSprintForUpdateAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var sprints = await context.Sprints.FromSqlInterpolated(
            $"SELECT * FROM \"Sprints\" WHERE \"ProjectId\" = {projectId} AND \"Id\" = {id} FOR UPDATE")
            .AsNoTracking().ToListAsync(cancellationToken);
        return sprints.SingleOrDefault();
    }

    public Task<bool> HasActiveSprintAsync(int projectId, CancellationToken cancellationToken) =>
        context.Sprints.AnyAsync(sprint => sprint.ProjectId == projectId && sprint.State == SprintState.Active, cancellationToken);

    public Task<bool> SprintHasStoriesAsync(int projectId, int id, CancellationToken cancellationToken) =>
        context.Stories.AnyAsync(story => story.ProjectId == projectId && story.SprintId == id, cancellationToken);

    public async Task<bool> DeleteSprintAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var deleted = await context.Sprints.Where(sprint => sprint.ProjectId == projectId && sprint.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        logger.LogDebug("PostgreSQL sprint delete for {SprintId} removed {RowCount} rows", id, deleted);
        return deleted > 0;
    }

    private async Task SaveSprintChangesAsync(int projectId, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CatalogDbContext.SprintNameUniqueIndex
            })
        {
            throw new DuplicateSprintNameException(exception);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation,
                ConstraintName: CatalogDbContext.SprintProjectForeignKey
            })
        {
            throw new SprintProjectNotFoundException(projectId, exception);
        }
    }
}
