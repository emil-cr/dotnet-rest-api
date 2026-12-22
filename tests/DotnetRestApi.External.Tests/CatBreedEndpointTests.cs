using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using org.company.api.Endpoints;
using org.company.business;
using org.company.external.TheCatApi;
using Xunit;

namespace org.company.external.Tests;

public sealed class CatBreedEndpointTests
{
    [Fact]
    public async Task RetrievesBreedsThroughBusinessServiceAndPreservesJsonContract()
    {
        var breed = new CatBreed
        {
            Id = "abys",
            Name = "Abyssinian",
            LifeSpan = "14 - 15",
            AdditionalData = new Dictionary<string, JsonElement>
            {
                ["weight"] = JsonSerializer.SerializeToElement(new { metric = "3 - 5" })
            }
        };
        await using var app = CreateApplication(new StubTheCatApiClient(token =>
            Task.FromResult<IReadOnlyList<CatBreed>>([breed])));
        await app.StartAsync();
        using var httpClient = app.GetTestClient();

        using var response = await httpClient.GetAsync("/api/v1/cat-breeds");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal("abys", result.GetProperty("id").GetString());
        Assert.Equal("Abyssinian", result.GetProperty("name").GetString());
        Assert.Equal("14 - 15", result.GetProperty("life_span").GetString());
        Assert.Equal("3 - 5", result.GetProperty("weight").GetProperty("metric").GetString());
        Assert.False(result.TryGetProperty("additionalData", out var ignored));
    }

    [Theory]
    [InlineData("http", HttpStatusCode.BadGateway)]
    [InlineData("json", HttpStatusCode.BadGateway)]
    [InlineData("timeout", HttpStatusCode.GatewayTimeout)]
    public async Task ReturnsSafeUpstreamErrors(string failureType, HttpStatusCode expectedStatus)
    {
        Exception exception = failureType switch
        {
            "http" => new HttpRequestException("sensitive-upstream-marker", null, HttpStatusCode.Unauthorized),
            "json" => new JsonException("sensitive-upstream-marker"),
            _ => new TaskCanceledException("sensitive-upstream-marker")
        };
        await using var app = CreateApplication(new StubTheCatApiClient(token =>
            Task.FromException<IReadOnlyList<CatBreed>>(exception)));
        await app.StartAsync();
        using var httpClient = app.GetTestClient();

        using var response = await httpClient.GetAsync("/api/v1/cat-breeds");
        var json = await response.Content.ReadAsStringAsync();

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.DoesNotContain("sensitive-upstream-marker", json);
    }

    [Fact]
    public async Task ReturnsServiceUnavailableWhenApiKeyIsMissing()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var httpClient = app.GetTestClient();

        using var response = await httpClient.GetAsync("/api/v1/cat-breeds");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Cat breeds service is not configured.", document.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task ProductionRejectsHttpEvenWithMockConfiguration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TheCatApi:BaseUrl"] = "http://localhost:9091/v1/",
            ["TheCatApi:ApiKey"] = TheCatApiOptions.MockApiKey,
            ["TheCatApi:UseWireMock"] = "true"
        }).Build();
        await using var app = CreateApplication(configuration: configuration);
        await app.StartAsync();
        using var httpClient = app.GetTestClient();

        using var response = await httpClient.GetAsync("/api/v1/cat-breeds");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private static WebApplication CreateApplication(ITheCatApiClient? client = null, IConfiguration? configuration = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddCatBreedServices(configuration ?? new ConfigurationBuilder().Build(),
            allowLocalHttp: builder.Environment.IsDevelopment());
        if (client is not null)
        {
            builder.Services.AddSingleton(client);
        }

        var app = builder.Build();
        app.MapGroup("/api/v1").MapCatBreeds();
        return app;
    }
}