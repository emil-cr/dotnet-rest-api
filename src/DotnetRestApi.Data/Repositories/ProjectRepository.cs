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

    public async Task<ProjectEntity?> GetProjectByIdAsync(int id, CancellationToken cancellationToken)
    {
        logger.LogDebug("Querying project {ProjectId} from PostgreSQL", id);
        var project = await context.Projects.AsNoTracking()
            .SingleOrDefaultAsync(project => project.Id == id, cancellationToken);
        logger.LogDebug("PostgreSQL project lookup for {ProjectId} completed with Found={Found}", id, project is not null);
        return project;
    }

    public async Task<ProjectEntity> AddProjectAsync(string name, string description, string key, CancellationToken cancellationToken)
    {
        var project = new ProjectEntity { Name = name, Description = description, Key = key };
        context.Projects.Add(project);
        await SaveProjectChangesAsync(cancellationToken);
        logger.LogDebug("Inserted project {ProjectId} into PostgreSQL", project.Id);
        return project;
    }

    public async Task<ProjectEntity?> UpdateProjectAsync(int id, string name, string description, CancellationToken cancellationToken)
    {
        var project = await context.Projects.SingleOrDefaultAsync(project => project.Id == id, cancellationToken);
        if (project is null)
        {
            return null;
        }

        project.Name = name;
        project.Description = description;
        await SaveProjectChangesAsync(cancellationToken);
        logger.LogDebug("Updated project {ProjectId} in PostgreSQL", id);
        return project;
    }

    public async Task<bool> DeleteProjectAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            var deleted = await context.Projects.Where(project => project.Id == id)
                .ExecuteDeleteAsync(cancellationToken);
            logger.LogDebug("PostgreSQL project delete for {ProjectId} removed {RowCount} rows", id, deleted);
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
