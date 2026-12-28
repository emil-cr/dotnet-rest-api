using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using org.company.business.Exceptions;
using org.company.business.Services;
using org.company.data;
using org.company.data.Entities;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class StoryRepositoryTests
{
    [Theory]
    [InlineData(8)]
    [InlineData(null)]
    public async Task UpdatesSuppliedEntityWithoutReloadingOrChangingStatusAndAssignment(int? storyPoints)
    {
        var story = new StoryEntity
        {
            Id = 42, Name = "Updated story", Description = "Updated details",
            ProjectId = 1, SprintId = 10, Status = StoryStatus.Closed, StoryPoints = storyPoints
        };
        await using var context = CreateContext(new SavingStoryInterceptor(story));
        var repository = new StoryRepository(context, NullLogger<StoryRepository>.Instance);

        var saved = await repository.UpdateStoryAsync(story, CancellationToken.None);

        Assert.Same(story, saved);
    }

    [Theory]
    [InlineData(StoryStatus.New, "New")]
    [InlineData(StoryStatus.InPreparation, "In preparation")]
    [InlineData(StoryStatus.Ready, "Ready")]
    [InlineData(StoryStatus.Development, "Development")]
    [InlineData(StoryStatus.Test, "Test")]
    [InlineData(StoryStatus.Completed, "Completed")]
    [InlineData(StoryStatus.Closed, "Closed")]
    public void StoryStatusConverterPreservesDatabaseValues(StoryStatus status, string value)
    {
        using var context = CreateContext(CreateDatabaseError("unused", PostgresErrorCodes.CheckViolation));
        var property = context.Model.FindEntityType(typeof(StoryEntity))!.FindProperty(nameof(StoryEntity.Status))!;
        var converter = property.GetTypeMapping().Converter!;
        Assert.Equal(value, converter.ConvertToProvider(status));
        Assert.Equal(status, converter.ConvertFromProvider(value));
    }

    [Fact]
    public void StoryStatusConverterRejectsUnknownValues()
    {
        using var context = CreateContext(CreateDatabaseError("unused", PostgresErrorCodes.CheckViolation));
        var property = context.Model.FindEntityType(typeof(StoryEntity))!.FindProperty(nameof(StoryEntity.Status))!;
        var converter = property.GetTypeMapping().Converter!;
        Assert.Throws<InvalidOperationException>(() => converter.ConvertFromProvider("InPreparation"));
        Assert.Throws<ArgumentOutOfRangeException>(() => converter.ConvertToProvider((StoryStatus)100));
    }

    [Theory]
    [InlineData(CatalogDbContext.StoryProjectForeignKey, typeof(NotFoundException))]
    [InlineData(CatalogDbContext.StorySprintForeignKey, typeof(InvalidStorySprintException))]
    public async Task ForeignKeyViolationsAreTranslated(string constraint, Type expectedType)
    {
        var error = CreateDatabaseError(constraint, PostgresErrorCodes.ForeignKeyViolation);
        await using var context = CreateContext(error);
        var service = CreateService(context);

        var exception = await Record.ExceptionAsync(() =>
            service.CreateAsync("ABCDE", "Story", "", null, CancellationToken.None));

        Assert.IsType(expectedType, exception);
    }

    [Theory]
    [InlineData(CatalogDbContext.StoryProjectForeignKey, PostgresErrorCodes.CheckViolation)]
    [InlineData("other_constraint", PostgresErrorCodes.ForeignKeyViolation)]
    public async Task UnrelatedDatabaseErrorsAreNotTranslated(string constraint, string sqlState)
    {
        var error = CreateDatabaseError(constraint, sqlState);
        await using var context = CreateContext(error);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            CreateService(context).CreateAsync("ABCDE", "Story", "", null, CancellationToken.None));

        Assert.Same(error, exception);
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

    private static StoryService CreateService(CatalogDbContext context)
    {
        var repository = new StoryRepository(context, NullLogger<StoryRepository>.Instance);
        var projectService = new ProjectService(new ProjectLookup(), NullLogger<ProjectService>.Instance);
        var sprintService = new SprintService(new SprintRepository(context, NullLogger<SprintRepository>.Instance),
            projectService, repository, new TestSprintStateChangedPublisher(), NullLogger<SprintService>.Instance);
        return new StoryService(repository, projectService, sprintService, NullLogger<StoryService>.Instance);
    }

    private sealed class ProjectLookup : IProjectRepository
    {
        public Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult<ProjectEntity?>(new ProjectEntity { Id = 42, Key = key, Name = "Project", Description = "" });

        public Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProjectEntity> AddProjectAsync(ProjectEntity project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProjectEntity> UpdateProjectAsync(ProjectEntity project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectNameExistsAsync(string name, int? excludedProjectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectKeyExistsAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectHasSprintsAsync(int projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectHasStoriesAsync(int projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class SavingStoryInterceptor(StoryEntity expected) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var entry = eventData.Context!.ChangeTracker.Entries<StoryEntity>().Single();
            Assert.Same(expected, entry.Entity);
            Assert.True(entry.Property(story => story.Name).IsModified);
            Assert.True(entry.Property(story => story.Description).IsModified);
            Assert.True(entry.Property(story => story.StoryPoints).IsModified);
            Assert.False(entry.Property(story => story.Status).IsModified);
            Assert.False(entry.Property(story => story.SprintId).IsModified);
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
