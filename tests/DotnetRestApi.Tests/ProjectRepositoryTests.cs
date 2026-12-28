using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using org.company.business.Exceptions;
using org.company.business.Services;
using org.company.data;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class ProjectRepositoryTests
{
    [Fact]
    public async Task PersistsAndReturnsTheSuppliedProjectEntity()
    {
        var project = new ProjectEntity { Key = "ABCDE", Name = "Alpha", Description = "Description" };
        await using var context = CreateContext(new SavingProjectInterceptor(project));
        var repository = new ProjectRepository(context, NullLogger<ProjectRepository>.Instance);

        var saved = await repository.AddProjectAsync(project, CancellationToken.None);

        Assert.Same(project, saved);
        Assert.Equal(42, saved.Id);
    }

    [Fact]
    public async Task UpdatesTheSuppliedProjectEntityWithoutLoadingIt()
    {
        var project = new ProjectEntity { Id = 42, Key = "ABCDE", Name = "Updated", Description = "Updated description" };
        await using var context = CreateContext(new SavingProjectInterceptor(project));
        var repository = new ProjectRepository(context, NullLogger<ProjectRepository>.Instance);

        var saved = await repository.UpdateProjectAsync(project, CancellationToken.None);

        Assert.Same(project, saved);
    }

    [Fact]
    public async Task DuplicateProjectKeyIsTranslatedToBusinessConflict()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.ProjectKeyUniqueIndex);
        await using var context = CreateContext(databaseError);
        var service = new ProjectService(
            new PrecheckedProjectRepository(new ProjectRepository(context, NullLogger<ProjectRepository>.Instance)),
            NullLogger<ProjectService>.Instance);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync("Alpha", "Description", "ABCDE", CancellationToken.None));

        var duplicate = Assert.IsType<DuplicateProjectKeyException>(exception.InnerException);
        Assert.Same(databaseError, duplicate.InnerException);
    }

    [Fact]
    public async Task DuplicateProjectNameIsTranslatedToBusinessConflict()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.ProjectNameUniqueIndex);
        await using var context = CreateContext(databaseError);
        var service = new ProjectService(
            new PrecheckedProjectRepository(new ProjectRepository(context, NullLogger<ProjectRepository>.Instance)),
            NullLogger<ProjectService>.Instance);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync("ALPHA", "Description", "ABCDE", CancellationToken.None));

        var duplicate = Assert.IsType<DuplicateProjectNameException>(exception.InnerException);
        Assert.Same(databaseError, duplicate.InnerException);
    }

    [Theory]
    [InlineData("another_constraint", PostgresErrorCodes.UniqueViolation)]
    [InlineData(CatalogDbContext.ProjectNameUniqueIndex, PostgresErrorCodes.CheckViolation)]
    [InlineData(CatalogDbContext.ProjectKeyUniqueIndex, PostgresErrorCodes.CheckViolation)]
    public async Task UnrelatedProjectDatabaseErrorsAreNotTranslated(string constraint, string sqlState)
    {
        var databaseError = CreateDatabaseError(constraint, sqlState);
        await using var context = CreateContext(databaseError);
        var repository = new ProjectRepository(context, NullLogger<ProjectRepository>.Instance);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            repository.AddProjectAsync(new ProjectEntity { Name = "Alpha", Description = "Description", Key = "ABCDE" }, CancellationToken.None));

        Assert.Same(databaseError, exception);
    }

    [Fact]
    public async Task DuplicateProjectNameOnUpdateIsTranslatedAfterPrecheck()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.ProjectNameUniqueIndex);
        await using var context = CreateContext(databaseError);
        var project = new ProjectEntity { Id = 42, Key = "ABCDE", Name = "Alpha", Description = "Description" };
        var service = new ProjectService(
            new PrecheckedProjectRepository(new ProjectRepository(context, NullLogger<ProjectRepository>.Instance), project),
            NullLogger<ProjectService>.Instance);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateAsync("ABCDE", "Beta", "Updated", CancellationToken.None));

        var duplicate = Assert.IsType<DuplicateProjectNameException>(exception.InnerException);
        Assert.Same(databaseError, duplicate.InnerException);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DependencyAddedAfterDeletionPrechecksPropagatesDatabaseError(bool hasSprints)
    {
        var project = new ProjectEntity { Id = 42, Key = "ABCDE", Name = "Alpha", Description = "Description" };
        await using var context = CreateContext(new SavingProjectInterceptor(project));
        var failure = new PostgresException("Concurrent foreign-key violation", "ERROR", "ERROR",
            PostgresErrorCodes.ForeignKeyViolation,
            constraintName: hasSprints ? CatalogDbContext.SprintProjectForeignKey : CatalogDbContext.StoryProjectForeignKey);
        var service = new ProjectService(
            new PrecheckedProjectRepository(new ProjectRepository(context, NullLogger<ProjectRepository>.Instance), project, failure),
            NullLogger<ProjectService>.Instance);

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            service.DeleteAsync("ABCDE", CancellationToken.None));

        Assert.Same(failure, exception);
    }

    private sealed class PrecheckedProjectRepository(
        IProjectRepository repository, ProjectEntity? existing = null, Exception? deleteError = null) : IProjectRepository
    {
        public Task<bool> ProjectNameExistsAsync(string name, int? excludedProjectId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task<bool> ProjectKeyExistsAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task<bool> ProjectHasSprintsAsync(int projectId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task<bool> ProjectHasStoriesAsync(int projectId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult(existing);
        public Task<ProjectEntity> AddProjectAsync(ProjectEntity project, CancellationToken cancellationToken) =>
            repository.AddProjectAsync(project, cancellationToken);
        public Task<ProjectEntity> UpdateProjectAsync(ProjectEntity project, CancellationToken cancellationToken) =>
            repository.UpdateProjectAsync(project, cancellationToken);
        public Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken) =>
            deleteError is null ? repository.DeleteProjectAsync(key, cancellationToken) : throw deleteError;
    }

    private static DbUpdateException CreateDatabaseError(
        string constraint, string sqlState = PostgresErrorCodes.UniqueViolation) =>
        new("internal database detail",
            new PostgresException("internal database detail", "ERROR", "ERROR", sqlState, constraintName: constraint));

    private static CatalogDbContext CreateContext(DbUpdateException exception) =>
        CreateContext(new FailingSaveChangesInterceptor(exception));

    private static CatalogDbContext CreateContext(SaveChangesInterceptor interceptor) =>
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused")
            .AddInterceptors(interceptor)
            .Options);

    private sealed class SavingProjectInterceptor(ProjectEntity expected) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var project = eventData.Context!.ChangeTracker.Entries<ProjectEntity>().Single().Entity;
            Assert.Same(expected, project);
            project.Id = 42;
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
        }
    }

    private sealed class FailingSaveChangesInterceptor(DbUpdateException exception) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
