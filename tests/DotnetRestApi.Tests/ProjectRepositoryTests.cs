using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using org.company.business.Exceptions;
using org.company.business.Services;
using org.company.data;
using org.company.data.Exceptions;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class ProjectRepositoryTests
{
    [Fact]
    public async Task DuplicateProjectKeyIsTranslatedToBusinessConflict()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.ProjectKeyUniqueIndex);
        await using var context = CreateContext(databaseError);
        var service = new ProjectService(
            new ProjectRepository(context, NullLogger<ProjectRepository>.Instance),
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
            new ProjectRepository(context, NullLogger<ProjectRepository>.Instance),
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
            repository.AddProjectAsync("Alpha", "Description", "ABCDE", CancellationToken.None));

        Assert.Same(databaseError, exception);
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

    private sealed class FailingSaveChangesInterceptor(DbUpdateException exception) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
