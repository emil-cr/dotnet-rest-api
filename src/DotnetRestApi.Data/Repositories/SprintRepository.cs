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
        logger.LogDebug("PostgreSQL returned {SprintCount} sprints for project {ProjectId}", sprints.Count, projectId);
        return sprints;
    }

    public async Task<SprintEntity?> GetSprintByIdAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        var sprint = await context.Sprints.AsNoTracking()
            .SingleOrDefaultAsync(sprint => sprint.ProjectId == projectId && sprint.Id == id, cancellationToken);
        logger.LogDebug("PostgreSQL sprint lookup for {SprintId} completed with Found={Found}", id, sprint is not null);
        return sprint;
    }

    public async Task<SprintEntity> AddSprintAsync(
        string name, DateOnly startDate, DateOnly endDate, SprintState state, int projectId, CancellationToken cancellationToken)
    {
        var sprint = new SprintEntity { Name = name, StartDate = startDate, EndDate = endDate, State = state, ProjectId = projectId };
        context.Sprints.Add(sprint);
        await SaveSprintChangesAsync(projectId, cancellationToken);
        logger.LogDebug("Inserted sprint {SprintId} into PostgreSQL", sprint.Id);
        return sprint;
    }

    public async Task<SprintEntity?> UpdateSprintAsync(
        int projectId, int id, string name, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await context.Sprints.Where(sprint => sprint.ProjectId == projectId && sprint.Id == id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(sprint => sprint.Name, name)
                    .SetProperty(sprint => sprint.StartDate, startDate)
                    .SetProperty(sprint => sprint.EndDate, endDate), cancellationToken);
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
        logger.LogDebug("Updated sprint {SprintId} in PostgreSQL", id);
        return await GetSprintByIdAsync(projectId, id, cancellationToken);
    }

    public async Task<bool> UpdateSprintStateAsync(
        int projectId, int id, SprintState expectedState, SprintState state, CancellationToken cancellationToken) =>
        await context.Sprints
            .Where(sprint => sprint.ProjectId == projectId && sprint.Id == id && sprint.State == expectedState)
            .ExecuteUpdateAsync(setters => setters.SetProperty(sprint => sprint.State, state), cancellationToken) > 0;

    public async Task<(SprintEntity? Sprint, SprintActivationError Error)> ActivateSprintAsync(
        int projectId, int id, Func<SprintEntity, CancellationToken, Task> beforeSave, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Serialize activations before publishing so a competing request cannot emit an event.
        var projects = await context.Projects.FromSqlInterpolated(
            $"SELECT * FROM \"Projects\" WHERE \"Id\" = {projectId} FOR UPDATE").ToListAsync(cancellationToken);
        if (projects.Count == 0)
        {
            return (null, SprintActivationError.ProjectNotFound);
        }
        var sprints = await context.Sprints.FromSqlInterpolated(
            $"SELECT * FROM \"Sprints\" WHERE \"ProjectId\" = {projectId} AND \"Id\" = {id} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var sprint = sprints.SingleOrDefault();
        if (sprint is null)
        {
            return (null, SprintActivationError.SprintNotFound);
        }
        if (sprint.State != SprintState.New)
        {
            return (null, SprintActivationError.SprintNotNew);
        }
        if (await context.Sprints.AnyAsync(item => item.ProjectId == projectId && item.State == SprintState.Active, cancellationToken))
        {
            return (null, SprintActivationError.ActiveSprintExists);
        }

        await beforeSave(sprint, cancellationToken);
        sprint.State = SprintState.Active;
        await SaveSprintChangesAsync(projectId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogDebug("Activated sprint {SprintId} in PostgreSQL", id);
        return (sprint, SprintActivationError.None);
    }

    public async Task<bool> DeleteSprintAsync(int projectId, int id, CancellationToken cancellationToken)
    {
        try
        {
            var deleted = await context.Sprints.Where(sprint => sprint.ProjectId == projectId && sprint.Id == id)
                .ExecuteDeleteAsync(cancellationToken);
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
