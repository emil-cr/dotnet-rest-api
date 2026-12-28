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
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused")
            .AddInterceptors(new FailingSaveChangesInterceptor(exception))
            .Options);

    private static SprintService CreateService(CatalogDbContext context) =>
        new(new SprintRepository(context, NullLogger<SprintRepository>.Instance),
            new ProjectStore(),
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

    private sealed class FailingSaveChangesInterceptor(DbUpdateException exception) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
