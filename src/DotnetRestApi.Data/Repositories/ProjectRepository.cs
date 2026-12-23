using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using org.company.data.Entities;
using org.company.data.Exceptions;

namespace org.company.data.Repositories;

public sealed class ProjectRepository(CatalogDbContext context, ILogger<ProjectRepository> logger) : IProjectRepository
{
    public async Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Querying projects from PostgreSQL");
        var projects = await context.Projects.AsNoTracking()
            .OrderBy(project => project.Id)
            .ToListAsync(cancellationToken);
        logger.LogDebug("PostgreSQL returned {ProjectCount} projects", projects.Count);
        return projects;
    }

    public async Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken) =>
        await context.Projects.AsNoTracking().SingleOrDefaultAsync(project => project.Key == key, cancellationToken);

    public async Task<ProjectEntity> AddProjectAsync(string name, string description, string key, CancellationToken cancellationToken)
    {
        var project = new ProjectEntity { Name = name, Description = description, Key = key };
        context.Projects.Add(project);
        await SaveProjectChangesAsync(cancellationToken);
        logger.LogDebug("Inserted project {ProjectId} into PostgreSQL", project.Id);
        return project;
    }

    public async Task<ProjectEntity?> UpdateProjectAsync(string key, string name, string description, CancellationToken cancellationToken)
    {
        var project = await context.Projects.SingleOrDefaultAsync(project => project.Key == key, cancellationToken);
        if (project is null)
        {
            return null;
        }

        project.Name = name;
        project.Description = description;
        await SaveProjectChangesAsync(cancellationToken);
        logger.LogDebug("Updated project {ProjectId} in PostgreSQL", project.Id);
        return project;
    }

    public async Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var deleted = await context.Projects.Where(project => project.Key == key)
                .ExecuteDeleteAsync(cancellationToken);
            logger.LogDebug("PostgreSQL project delete for {ProjectKey} removed {RowCount} rows", key, deleted);
            return deleted > 0;
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && exception.ConstraintName == CatalogDbContext.SprintProjectForeignKey)
        {
            throw new ProjectHasSprintsException(exception);
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.ForeignKeyViolation
            && exception.ConstraintName == CatalogDbContext.StoryProjectForeignKey)
        {
            throw new ProjectHasStoriesException(exception);
        }
    }

    private async Task SaveProjectChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CatalogDbContext.ProjectNameUniqueIndex
            })
        {
            throw new DuplicateProjectNameException(exception);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CatalogDbContext.ProjectKeyUniqueIndex
            })
        {
            throw new DuplicateProjectKeyException(exception);
        }
    }
}
