using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using org.company.api.Endpoints;
using org.company.api.Endpoints.v1;
using org.company.api.Endpoints.v2;
using org.company.api.Middleware;
using org.company.business.Exceptions;
using org.company.business.Services;
using BusinessCategory = org.company.business.Models.Category;
using BusinessProduct = org.company.business.Models.Product;
using Xunit;

namespace org.company.external.Tests;

public sealed class CatalogWriteEndpointTests
{
    [Theory]
    [InlineData("raw")]
    [InlineData("mapped")]
    public async Task CreatesUpdatesAndDeletesProducts(string emailClaim)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.AuthenticateProductWriter();
        client.DefaultRequestHeaders.Add("X-Test-Email-Claim", emailClaim);

        using var created = await client.PostAsJsonAsync("/api/v1/products",
            new { name = "Stapler", price = 9.5m, createdBy = "forged@example.com", changedBy = "forged@example.com" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.EndsWith("/api/v1/products/10", created.Headers.Location?.ToString());
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("writer@example.com", createdBody.RootElement.GetProperty("createdBy").GetString());
        Assert.Equal("writer@example.com", createdBody.RootElement.GetProperty("changedBy").GetString());

        client.DefaultRequestHeaders.Remove("X-Test-Email");
        client.DefaultRequestHeaders.Add("X-Test-Email", "editor@example.com");
        using var updated = await client.PutAsJsonAsync("/api/v1/products/10", new { name = "Stapler Pro", price = 12m });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var body = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("Stapler Pro", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("writer@example.com", body.RootElement.GetProperty("createdBy").GetString());
        Assert.Equal("editor@example.com", body.RootElement.GetProperty("changedBy").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/products/999", new { name = "x", price = 1m })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/products/10")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/products/999")).StatusCode);
    }

    [Theory]
    [InlineData("POST", null)]
    [InlineData("PUT", null)]
    [InlineData("POST", " ")]
    [InlineData("PUT", " ")]
    public async Task ProductWritesRejectTokensWithoutEmail(string method, string? email)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "writer");
        if (email is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Email", email);
        }
        using var request = new HttpRequestMessage(new HttpMethod(method),
            method == "POST" ? "/api/v1/products" : "/api/v1/products/10")
        {
            Content = JsonContent.Create(new { name = "Stapler", price = 9.5m })
        };

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    public async Task ProductWritesRejectUnauthenticatedRequests(string method)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(new HttpMethod(method),
            method == "POST" ? "/api/v1/products" : "/api/v1/products/10")
        {
            Content = JsonContent.Create(new { name = "Stapler", price = 9.5m })
        };

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/categories", "name")]
    [InlineData("/api/v2/categories", "displayName")]
    public async Task ManagesCategoriesInBothApiVersions(string path, string nameProperty)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{path}/7")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{path}/999")).StatusCode);

        using var created = await client.PostAsJsonAsync(path, new Dictionary<string, string> { [nameProperty] = "Office" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.EndsWith($"{path}/10", created.Headers.Location?.ToString());

        using var updated = await client.PutAsJsonAsync($"{path}/7", new Dictionary<string, string> { [nameProperty] = "Renamed" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{path}/7")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{path}/999")).StatusCode);
    }

    private static WebApplication CreateApplication()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IProductService, StubProductService>();
        builder.Services.AddSingleton<ICategoryService, StubCategoryService>();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddProductTestAuthentication();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        var v1 = app.MapGroup("/api/v1");
        v1.MapProducts();
        v1.MapCategories();
        app.MapGroup("/api/v2").MapCategoriesV2();
        return app;
    }

    private sealed class StubProductService : IProductService
    {
        public Task<IReadOnlyList<BusinessProduct>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BusinessProduct>>([]);

        public Task<BusinessProduct> GetByIdAsync(int id, CancellationToken cancellationToken) =>
            throw new NotFoundException("Product", id);

        public Task<BusinessProduct> CreateAsync(string name, decimal price, string email, CancellationToken cancellationToken) =>
            Task.FromResult(new BusinessProduct(10, name, price, email, email));

        public Task<BusinessProduct> UpdateAsync(int id, string name, decimal price, string email, CancellationToken cancellationToken) =>
            id == 10 ? Task.FromResult(new BusinessProduct(id, name, price, "writer@example.com", email)) : throw new NotFoundException("Product", id);

        public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
            id == 10 ? Task.CompletedTask : throw new NotFoundException("Product", id);
    }

    private sealed class StubCategoryService : ICategoryService
    {
        public Task<IReadOnlyList<BusinessCategory>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BusinessCategory>>([]);

        public Task<BusinessCategory> GetByIdAsync(int id, CancellationToken cancellationToken) =>
            id == 7 ? Task.FromResult(new BusinessCategory(id, "Existing")) : throw new NotFoundException("Category", id);

        public Task<BusinessCategory> CreateAsync(string name, CancellationToken cancellationToken) =>
            Task.FromResult(new BusinessCategory(10, name));

        public Task<BusinessCategory> UpdateAsync(int id, string name, CancellationToken cancellationToken) =>
            id == 7 ? Task.FromResult(new BusinessCategory(id, name)) : throw new NotFoundException("Category", id);

        public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
            id == 7 ? Task.CompletedTask : throw new NotFoundException("Category", id);
    }
}
