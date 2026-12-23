using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using org.company.business.Exceptions;
using org.company.business.Services;
using org.company.data;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class StoryRepositoryTests
{
    [Theory]
    [InlineData(CatalogDbContext.StoryProjectForeignKey, typeof(NotFoundException))]
    [InlineData(CatalogDbContext.StorySprintForeignKey, typeof(InvalidStorySprintException))]
    public async Task ForeignKeyViolationsAreTranslated(string constraint, Type expectedType)
    {
        var error = CreateDatabaseError(constraint, PostgresErrorCodes.ForeignKeyViolation);
        await using var context = CreateContext(error);
        var service = CreateService(context);

        var exception = await Record.ExceptionAsync(() =>
            service.CreateAsync("Story", "", "New", 42, 3, null, CancellationToken.None));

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
            CreateService(context).CreateAsync("Story", "", "New", 42, 3, null, CancellationToken.None));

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
        new(new StoryRepository(context, NullLogger<StoryRepository>.Instance), NullLogger<StoryService>.Instance);

    private sealed class FailingSaveChangesInterceptor(DbUpdateException exception) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
