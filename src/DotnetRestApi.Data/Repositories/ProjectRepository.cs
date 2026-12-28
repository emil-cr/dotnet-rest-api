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

    public Task<bool> ProjectNameExistsAsync(string name, int? excludedProjectId, CancellationToken cancellationToken) =>
        context.Projects
            .FromSql($"""SELECT * FROM "Projects" WHERE "NormalizedName" = lower({name})""")
            .AnyAsync(project => excludedProjectId == null || project.Id != excludedProjectId, cancellationToken);

    public Task<bool> ProjectKeyExistsAsync(string key, CancellationToken cancellationToken) =>
        context.Projects.AnyAsync(project => project.Key == key, cancellationToken);

    public Task<bool> ProjectHasSprintsAsync(int projectId, CancellationToken cancellationToken) =>
        context.Sprints.AnyAsync(sprint => sprint.ProjectId == projectId, cancellationToken);

    public Task<bool> ProjectHasStoriesAsync(int projectId, CancellationToken cancellationToken) =>
        context.Stories.AnyAsync(story => story.ProjectId == projectId, cancellationToken);

    public async Task<ProjectEntity> AddProjectAsync(ProjectEntity project, CancellationToken cancellationToken)
    {
        context.Projects.Add(project);
        await SaveProjectChangesAsync(cancellationToken);
        logger.LogDebug("Inserted project {ProjectId} into PostgreSQL", project.Id);
        return project;
    }

    public async Task<ProjectEntity> UpdateProjectAsync(ProjectEntity project, CancellationToken cancellationToken)
    {
        context.Projects.Update(project);
        await SaveProjectChangesAsync(cancellationToken);
        logger.LogDebug("Updated project {ProjectId} in PostgreSQL", project.Id);
        return project;
    }

    public async Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken)
    {
        var deleted = await context.Projects.Where(project => project.Key == key)
            .ExecuteDeleteAsync(cancellationToken);
        logger.LogDebug("PostgreSQL project delete for {ProjectKey} removed {RowCount} rows", key, deleted);
        return deleted > 0;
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
