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

public sealed class SprintRepositoryTests
{
    [Fact]
    public async Task DuplicateNameIsTranslatedToConflict()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.SprintNameUniqueIndex, PostgresErrorCodes.UniqueViolation);
        await using var context = CreateContext(databaseError);
        var service = CreateService(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync("Sprint", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "New", 1, CancellationToken.None));

        Assert.Same(databaseError, Assert.IsType<DuplicateSprintNameException>(exception.InnerException).InnerException);
    }

    [Fact]
    public async Task MissingProjectIsTranslatedToNotFound()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.SprintProjectForeignKey, PostgresErrorCodes.ForeignKeyViolation);
        await using var context = CreateContext(databaseError);
        var service = CreateService(context);

        var exception = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CreateAsync("Sprint", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "New", 42, CancellationToken.None));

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
            CreateService(context).CreateAsync("Sprint", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "New", 1, CancellationToken.None));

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
            new ProjectRepository(context, NullLogger<ProjectRepository>.Instance),
            NullLogger<SprintService>.Instance);

    private sealed class FailingSaveChangesInterceptor(DbUpdateException exception) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
