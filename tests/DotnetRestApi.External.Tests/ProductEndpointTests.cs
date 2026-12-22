using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using org.company.api.Endpoints;
using org.company.api.Endpoints.v1;
using org.company.api.Middleware;
using org.company.business.Exceptions;
using org.company.business.Services;
using BusinessProduct = org.company.business.Models.Product;
using Xunit;

namespace org.company.external.Tests;

public sealed class ProductEndpointTests
{
    [Theory]
    [InlineData("/api/v1/products")]
    [InlineData("/api/v1.1/products")]
    [InlineData("/api/v2.0/products")]
    public async Task RetrievesProductsFromSupportedApiVersions(string path)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var httpClient = app.GetTestClient();

        using var response = await httpClient.GetAsync(path);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var product = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal(1, product.GetProperty("id").GetInt32());
        Assert.Equal("Test product", product.GetProperty("name").GetString());
        Assert.Equal(12.5m, product.GetProperty("price").GetDecimal());

        using var byIdResponse = await httpClient.GetAsync($"{path}/1");
        using var byIdDocument = JsonDocument.Parse(await byIdResponse.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, byIdResponse.StatusCode);
        Assert.Equal(1, byIdDocument.RootElement.GetProperty("id").GetInt32());
    }

    private static WebApplication CreateApplication()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<IProductService>(new StubProductService());
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddProductTestAuthentication();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGroup("/api/v1").MapProducts();
        app.MapGroup("/api/v1.1").MapProductsV11();
        app.MapGroup("/api/v2.0").MapProductsV2();
        return app;
    }

    private sealed class StubProductService : IProductService
    {
        private static readonly BusinessProduct Product = new(1, "Test product", 12.5m, null, null);

        public Task<IReadOnlyList<BusinessProduct>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BusinessProduct>>([Product]);

        public Task<BusinessProduct> GetByIdAsync(int id, CancellationToken cancellationToken) =>
            id == Product.Id ? Task.FromResult(Product) : throw new NotFoundException("Product", id);

        public Task<BusinessProduct> CreateAsync(string name, decimal price, string email, CancellationToken cancellationToken) =>
            Task.FromResult(new BusinessProduct(2, name, price, email, email));

        public Task<BusinessProduct> UpdateAsync(int id, string name, decimal price, string email, CancellationToken cancellationToken) =>
            id == Product.Id ? Task.FromResult(new BusinessProduct(id, name, price, Product.CreatedBy, email)) : throw new NotFoundException("Product", id);

        public Task DeleteAsync(int id, CancellationToken cancellationToken) =>
            id == Product.Id ? Task.CompletedTask : throw new NotFoundException("Product", id);
    }
}