using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using org.company.api.Endpoints.v1;
using org.company.api.Middleware;
using org.company.business.Exceptions;
using org.company.business.Services;
using org.company.data;
using org.company.data.Exceptions;
using org.company.data.Readers;
using org.company.data.Writers;
using Xunit;

namespace org.company.external.Tests;

public sealed class ProductConflictTests
{
    [Fact]
    public async Task DuplicateNameIsTranslatedToBusinessConflict()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.ProductNameUniqueIndex);
        await using var context = CreateContext(databaseError);
        var service = CreateService(context);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync("NOTEBOOK", 2m, "writer@example.com", CancellationToken.None));

        var duplicate = Assert.IsType<DuplicateProductNameException>(exception.InnerException);
        Assert.Same(databaseError, duplicate.InnerException);
    }

    [Theory]
    [InlineData("PK_Products", PostgresErrorCodes.UniqueViolation)]
    [InlineData(CatalogDbContext.ProductNameUniqueIndex, PostgresErrorCodes.CheckViolation)]
    public async Task UnrelatedDatabaseErrorsAreNotTranslated(string constraint, string sqlState)
    {
        var databaseError = CreateDatabaseError(constraint, sqlState);
        await using var context = CreateContext(databaseError);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            CreateService(context).CreateAsync("Notebook", 2m, "writer@example.com", CancellationToken.None));

        Assert.Same(databaseError, exception);
    }

    [Fact]
    public async Task DuplicateProjectNameIsTranslatedToBusinessConflict()
    {
        var databaseError = CreateDatabaseError(CatalogDbContext.ProjectNameUniqueIndex);
        await using var context = CreateContext(databaseError);
        var service = new ProjectService(
            new CatalogReader(context, NullLogger<CatalogReader>.Instance),
            new CatalogWriter(context, NullLogger<CatalogWriter>.Instance),
            NullLogger<ProjectService>.Instance);

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync("ALPHA", "Description", CancellationToken.None));

        var duplicate = Assert.IsType<DuplicateProjectNameException>(exception.InnerException);
        Assert.Same(databaseError, duplicate.InnerException);
    }

    [Theory]
    [InlineData(CatalogDbContext.ProductNameUniqueIndex, PostgresErrorCodes.UniqueViolation)]
    [InlineData(CatalogDbContext.ProjectNameUniqueIndex, PostgresErrorCodes.CheckViolation)]
    public async Task UnrelatedProjectDatabaseErrorsAreNotTranslated(string constraint, string sqlState)
    {
        var databaseError = CreateDatabaseError(constraint, sqlState);
        await using var context = CreateContext(databaseError);
        var writer = new CatalogWriter(context, NullLogger<CatalogWriter>.Instance);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            writer.AddProjectAsync("Alpha", "Description", CancellationToken.None));

        Assert.Same(databaseError, exception);
    }

    [Fact]
    public async Task DuplicatePostReturnsSafeConflictProblemDetails()
    {
        await using var context = CreateContext(CreateDatabaseError(CatalogDbContext.ProductNameUniqueIndex));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IProductService>(CreateService(context));
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
        builder.Services.AddProductTestAuthentication();
        await using var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGroup("/api/v1").MapProducts();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.AuthenticateProductWriter();

        using var response = await client.PostAsJsonAsync("/api/v1/products", new { name = "NOTEBOOK", price = 2m });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(409, problem.Status);
        Assert.Equal("Conflict", problem.Title);
        Assert.Equal("A product with the same name already exists.", problem.Detail);
        Assert.Equal("/api/v1/products", problem.Instance);
        Assert.DoesNotContain("internal database detail", await response.Content.ReadAsStringAsync());
    }

    private static DbUpdateException CreateDatabaseError(
        string constraint, string sqlState = PostgresErrorCodes.UniqueViolation) =>
        new("internal database detail",
            new PostgresException("internal database detail", "ERROR", "ERROR", sqlState, constraintName: constraint));

    private static CatalogDbContext CreateContext(DbUpdateException exception) =>
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused")
            .AddInterceptors(new FailingSaveChangesInterceptor(exception))
            .Options);

    private static ProductService CreateService(CatalogDbContext context) =>
        new(new CatalogReader(context, NullLogger<CatalogReader>.Instance),
            new CatalogWriter(context, NullLogger<CatalogWriter>.Instance),
            NullLogger<ProductService>.Instance);

    private sealed class FailingSaveChangesInterceptor(DbUpdateException exception) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            throw exception;
    }
}
