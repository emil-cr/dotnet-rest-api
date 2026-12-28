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
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused")
            .AddInterceptors(new FailingSaveChangesInterceptor(exception))
            .Options);

    private static StoryService CreateService(CatalogDbContext context) =>
        new(new StoryRepository(context, NullLogger<StoryRepository>.Instance), new ProjectLookup(),
            new SprintRepository(context, NullLogger<SprintRepository>.Instance), NullLogger<StoryService>.Instance);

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

    private sealed class FailingSaveChangesInterceptor(DbUpdateException exception) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
