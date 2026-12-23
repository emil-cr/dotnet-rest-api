using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using org.company.data.Entities;
using org.company.data.Exceptions;

namespace org.company.data.Repositories;

public sealed class SprintRepository(CatalogDbContext context, ILogger<SprintRepository> logger) : ISprintRepository
{
    public async Task<IReadOnlyList<SprintEntity>> GetSprintsAsync(CancellationToken cancellationToken)
    {
        var sprints = await context.Sprints.AsNoTracking().OrderBy(sprint => sprint.Id).ToListAsync(cancellationToken);
        logger.LogDebug("PostgreSQL returned {SprintCount} sprints", sprints.Count);
        return sprints;
    }

    public async Task<IReadOnlyList<SprintEntity>> GetSprintsByProjectIdAsync(int projectId, CancellationToken cancellationToken)
    {
        var sprints = await context.Sprints.AsNoTracking()
            .Where(sprint => sprint.ProjectId == projectId)
            .OrderBy(sprint => sprint.Id)
            .ToListAsync(cancellationToken);
        logger.LogDebug("PostgreSQL returned {SprintCount} sprints for project {ProjectId}", sprints.Count, projectId);
        return sprints;
    }

    public async Task<SprintEntity?> GetSprintByIdAsync(int id, CancellationToken cancellationToken)
    {
        var sprint = await context.Sprints.AsNoTracking().SingleOrDefaultAsync(sprint => sprint.Id == id, cancellationToken);
        logger.LogDebug("PostgreSQL sprint lookup for {SprintId} completed with Found={Found}", id, sprint is not null);
        return sprint;
    }

    public async Task<SprintEntity> AddSprintAsync(
        string name, DateOnly startDate, DateOnly endDate, string state, int projectId, CancellationToken cancellationToken)
    {
        var sprint = new SprintEntity { Name = name, StartDate = startDate, EndDate = endDate, State = state, ProjectId = projectId };
        context.Sprints.Add(sprint);
        await SaveSprintChangesAsync(projectId, cancellationToken);
        logger.LogDebug("Inserted sprint {SprintId} into PostgreSQL", sprint.Id);
        return sprint;
    }

    public async Task<SprintEntity?> UpdateSprintAsync(
        int id, string name, DateOnly startDate, DateOnly endDate, string state, int projectId, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await context.Sprints.Where(sprint => sprint.Id == id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(sprint => sprint.Name, name)
                    .SetProperty(sprint => sprint.StartDate, startDate)
                    .SetProperty(sprint => sprint.EndDate, endDate)
                    .SetProperty(sprint => sprint.State, state)
                    .SetProperty(sprint => sprint.ProjectId, projectId), cancellationToken);
            if (updated == 0)
            {
                return null;
            }
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.UniqueViolation
            && exception.ConstraintName == CatalogDbContext.SprintNameUniqueIndex)
        {
            throw new DuplicateSprintNameException(exception);
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && exception.ConstraintName == CatalogDbContext.SprintProjectForeignKey)
        {
            throw new SprintProjectNotFoundException(projectId, exception);
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && exception.ConstraintName == CatalogDbContext.StorySprintForeignKey)
        {
            throw new SprintHasStoriesException(exception);
        }

        logger.LogDebug("Updated sprint {SprintId} in PostgreSQL", id);
        return new SprintEntity { Id = id, Name = name, StartDate = startDate, EndDate = endDate, State = state, ProjectId = projectId };
    }

    public async Task<bool> DeleteSprintAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            var deleted = await context.Sprints.Where(sprint => sprint.Id == id).ExecuteDeleteAsync(cancellationToken);
            logger.LogDebug("PostgreSQL sprint delete for {SprintId} removed {RowCount} rows", id, deleted);
            return deleted > 0;
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && exception.ConstraintName == CatalogDbContext.StorySprintForeignKey)
        {
            throw new SprintHasStoriesException(exception);
        }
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
