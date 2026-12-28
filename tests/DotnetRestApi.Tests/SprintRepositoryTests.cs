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

public sealed class SprintRepositoryTests
{
    [Fact]
    public async Task PersistsAndReturnsTheSuppliedSprintEntity()
    {
        var sprint = new SprintEntity
        {
            Name = "Sprint",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 14),
            State = SprintState.New,
            ProjectId = 1
        };
        await using var context = CreateContext(new SavingSprintInterceptor(sprint));
        var repository = new SprintRepository(context, NullLogger<SprintRepository>.Instance);

        var saved = await repository.AddSprintAsync(sprint, CancellationToken.None);

        Assert.Same(sprint, saved);
        Assert.Equal(42, saved.Id);
    }

    [Theory]
    [InlineData(false, SprintState.New)]
    [InlineData(true, SprintState.Active)]
    [InlineData(true, SprintState.Closed)]
    public async Task UpdatesAndReturnsTheSuppliedSprintEntityWithoutReloading(bool updateState, SprintState state)
    {
        var sprint = new SprintEntity
        {
            Id = 42,
            Name = "Updated sprint",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 14),
            State = state,
            ProjectId = 1
        };
        await using var context = CreateContext(new SavingSprintInterceptor(sprint, updateState));
        var repository = new SprintRepository(context, NullLogger<SprintRepository>.Instance);

        var saved = await repository.UpdateSprintAsync(sprint, CancellationToken.None, updateState);

        Assert.Same(sprint, saved);
    }

    [Theory]
    [InlineData(SprintState.New, "New")]
    [InlineData(SprintState.Active, "Active")]
    [InlineData(SprintState.Closed, "Closed")]
    public void SprintStateConverterPreservesDatabaseValues(SprintState state, string value)
    {
        using var context = CreateContext(CreateDatabaseError("unused", PostgresErrorCodes.CheckViolation));
        var property = context.Model.FindEntityType(typeof(SprintEntity))!.FindProperty(nameof(SprintEntity.State))!;
        var converter = property.GetTypeMapping().Converter!;
        Assert.Equal(value, converter.ConvertToProvider(state));
        Assert.Equal(state, converter.ConvertFromProvider(value));
    }

    [Fact]
    public void SprintStateConverterRejectsUnknownValues()
    {
        using var context = CreateContext(CreateDatabaseError("unused", PostgresErrorCodes.CheckViolation));
        var converter = context.Model.FindEntityType(typeof(SprintEntity))!
            .FindProperty(nameof(SprintEntity.State))!.GetTypeMapping().Converter!;
        Assert.Throws<InvalidOperationException>(() => converter.ConvertFromProvider("active"));
        Assert.Throws<ArgumentOutOfRangeException>(() => converter.ConvertToProvider((SprintState)100));
    }

    [Fact]
    public async Task DuplicateNameIsTranslatedToConflict()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.SprintNameUniqueIndex, PostgresErrorCodes.UniqueViolation);
        await using var context = CreateContext(databaseError);
        var service = CreateService(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync("ALPHA", "Sprint", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), CancellationToken.None));

        Assert.Same(databaseError, Assert.IsType<DuplicateSprintNameException>(exception.InnerException).InnerException);
    }

    [Fact]
    public async Task MissingProjectIsTranslatedToNotFound()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.SprintProjectForeignKey, PostgresErrorCodes.ForeignKeyViolation);
        await using var context = CreateContext(databaseError);
        var service = CreateService(context);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CreateAsync("NOPEE", "Sprint", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), CancellationToken.None));

        Assert.Equal("Project", exception.Resource);
        Assert.Equal(42, exception.Id);
    }

    [Theory]
    [InlineData(CatalogDbContext.SprintNameUniqueIndex, PostgresErrorCodes.CheckViolation)]
    [InlineData(CatalogDbContext.SprintProjectForeignKey, PostgresErrorCodes.UniqueViolation)]
    [InlineData("other_constraint", PostgresErrorCodes.ForeignKeyViolation)]
    public async Task UnrelatedDatabaseErrorsAreNotTranslated(string constraint, string sqlState)
    {
        var databaseError = CreateDatabaseError(constraint, sqlState);
        await using var context = CreateContext(databaseError);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            CreateService(context).CreateAsync("ALPHA", "Sprint", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), CancellationToken.None));

        Assert.Same(databaseError, exception);
    }

    private static DbUpdateException CreateDatabaseError(string constraint, string sqlState) =>
        new("internal database detail",
            new PostgresException("internal database detail", "ERROR", "ERROR", sqlState, constraintName: constraint));

    private static CatalogDbContext CreateContext(DbUpdateException exception) =>
        CreateContext(new FailingSaveChangesInterceptor(exception));

    private static CatalogDbContext CreateContext(SaveChangesInterceptor interceptor) =>
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused")
            .AddInterceptors(interceptor)
            .Options);

    private static SprintService CreateService(CatalogDbContext context) =>
        new(new SprintRepository(context, NullLogger<SprintRepository>.Instance),
            new ProjectService(new ProjectStore(), NullLogger<ProjectService>.Instance),
            new StoryRepository(context, NullLogger<StoryRepository>.Instance),
            new TestSprintClosedPublisher(),
            new TestSprintActivatedPublisher(),
            NullLogger<SprintService>.Instance);

    private sealed class ProjectStore : IProjectRepository
    {
        public Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult<ProjectEntity?>(new ProjectEntity
            {
                Id = key == "NOPEE" ? 42 : 1, Key = key, Name = "Project", Description = ""
            });
        public Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProjectEntity> AddProjectAsync(ProjectEntity project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProjectEntity> UpdateProjectAsync(ProjectEntity project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectNameExistsAsync(string name, int? excludedProjectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectKeyExistsAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectHasSprintsAsync(int projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectHasStoriesAsync(int projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class SavingSprintInterceptor(SprintEntity expected, bool? expectedStateUpdate = null) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var sprint = eventData.Context!.ChangeTracker.Entries<SprintEntity>().Single().Entity;
            Assert.Same(expected, sprint);
            if (expectedStateUpdate is bool updateState)
                Assert.Equal(updateState, eventData.Context.Entry(sprint).Property(item => item.State).IsModified);
            sprint.Id = 42;
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
        }
    }

    private sealed class FailingSaveChangesInterceptor(DbUpdateException exception) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
