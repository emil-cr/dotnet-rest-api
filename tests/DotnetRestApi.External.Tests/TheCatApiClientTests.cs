using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using org.company.external.TheCatApi;
using Xunit;

namespace org.company.external.Tests;

public sealed class TheCatApiClientTests
{
    [Fact]
    public async Task SendsApiKeyInHeaderAndPreservesBreedFields()
    {
        using var httpClient = CreateHttpClient((request, cancellationToken) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/v1/breeds", request.RequestUri!.AbsolutePath);
            Assert.Equal("?limit=100&page=0", request.RequestUri.Query);
            Assert.Equal("test-api-key", Assert.Single(request.Headers.GetValues("x-api-key")));
            Assert.DoesNotContain("test-api-key", request.RequestUri.ToString());
            return Task.FromResult(JsonResponse("""
                [{"id":"abys","name":"Abyssinian","origin":"Egypt","life_span":"14 - 15","weight":{"metric":"3 - 5"}}]
                """));
        });

        var breeds = await CreateClient(httpClient).GetAllBreedsAsync(CancellationToken.None);

        var breed = Assert.Single(breeds);
        Assert.Equal("Abyssinian", breed.Name);
        Assert.Equal("Egypt", breed.Origin);
        Assert.Equal("14 - 15", breed.LifeSpan);
        Assert.Equal("3 - 5", breed.AdditionalData!["weight"].GetProperty("metric").GetString());
    }

    [Fact]
    public async Task ReadsAllPagesAndRemovesDuplicateIds()
    {
        var requestCount = 0;
        using var httpClient = CreateHttpClient((request, cancellationToken) =>
        {
            Assert.Contains($"page={requestCount}", request.RequestUri!.Query);
            var batch = requestCount++ == 0
                ? Enumerable.Range(0, 100).Select(CreateBreed).ToArray()
                : new[] { CreateBreed(99), CreateBreed(100) };
            return Task.FromResult(JsonResponse(JsonSerializer.Serialize(batch)));
        });

        var breeds = await CreateClient(httpClient).GetAllBreedsAsync(CancellationToken.None);

        Assert.Equal(101, breeds.Count);
        Assert.Equal(2, requestCount);
    }

    [Fact]
    public async Task StopsIfUpstreamIgnoresPagination()
    {
        var requestCount = 0;
        var json = JsonSerializer.Serialize(Enumerable.Range(0, 100).Select(CreateBreed));
        using var httpClient = CreateHttpClient((request, cancellationToken) =>
        {
            requestCount++;
            return Task.FromResult(JsonResponse(json));
        });

        var breeds = await CreateClient(httpClient).GetAllBreedsAsync(CancellationToken.None);

        Assert.Equal(100, breeds.Count);
        Assert.Equal(2, requestCount);
    }

    [Fact]
    public async Task ReturnsEmptyCollectionForEmptyResponse()
    {
        using var httpClient = CreateHttpClient((request, cancellationToken) => Task.FromResult(JsonResponse("[]")));

        Assert.Empty(await CreateClient(httpClient).GetAllBreedsAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task PropagatesUpstreamHttpFailure(HttpStatusCode statusCode)
    {
        using var httpClient = CreateHttpClient((request, cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(statusCode)));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            CreateClient(httpClient).GetAllBreedsAsync(CancellationToken.None));

        Assert.Equal(statusCode, exception.StatusCode);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("not json")]
    public async Task RejectsInvalidResponses(string json)
    {
        using var httpClient = CreateHttpClient((request, cancellationToken) => Task.FromResult(JsonResponse(json)));

        await Assert.ThrowsAsync<JsonException>(() => CreateClient(httpClient).GetAllBreedsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var httpClient = CreateHttpClient((request, cancellationToken) =>
            Task.FromCanceled<HttpResponseMessage>(cancellationToken));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateClient(httpClient).GetAllBreedsAsync(cancellation.Token));
    }

    [Fact]
    public async Task MissingKeyIsRejectedBeforeSendingRequest()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddExternalApiClients(configuration);
        services.AddHttpClient<ITheCatApiClient, TheCatApiClient>()
            .ConfigurePrimaryHttpMessageHandler(() => new StubHttpMessageHandler((request, cancellationToken) =>
                throw new InvalidOperationException("A request must not be sent without a key.")));
        using var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<ITheCatApiClient>();

        await Assert.ThrowsAsync<OptionsValidationException>(() => client.GetAllBreedsAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("https://cats.example.test/custom/v1")]
    [InlineData("https://cats.example.test/custom/v1/")]
    public async Task UsesConfiguredBaseUrl(string baseUrl)
    {
        using var provider = CreateConfiguredProvider(baseUrl, (request, cancellationToken) =>
        {
            Assert.Equal("https://cats.example.test/custom/v1/breeds?limit=100&page=0", request.RequestUri!.ToString());
            Assert.Equal("test-api-key", Assert.Single(request.Headers.GetValues("x-api-key")));
            return Task.FromResult(JsonResponse("[]"));
        });

        Assert.Empty(await provider.GetRequiredService<ITheCatApiClient>().GetAllBreedsAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("http://cats.example.test/v1/")]
    [InlineData("https://user:password@cats.example.test/v1/")]
    [InlineData("https://cats.example.test/v1/?api_key=secret")]
    [InlineData("https://cats.example.test/v1/#fragment")]
    [InlineData("not-a-url")]
    [InlineData("")]
    public async Task RejectsInvalidBaseUrlBeforeSendingRequest(string baseUrl)
    {
        using var provider = CreateConfiguredProvider(baseUrl, (request, cancellationToken) =>
            throw new InvalidOperationException("A request must not be sent to an invalid base URL."));

        await Assert.ThrowsAsync<OptionsValidationException>(() =>
            provider.GetRequiredService<ITheCatApiClient>().GetAllBreedsAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(false, "http://localhost:9091/v1/", "wiremock-dev-key", false)]
    [InlineData(true, "http://localhost:9091/v1/", "wiremock-dev-key", true)]
    [InlineData(true, "http://127.0.0.1:9091/v1/", "wiremock-dev-key", true)]
    [InlineData(true, "http://[::1]:9091/v1/", "wiremock-dev-key", true)]
    [InlineData(true, "http://mock.example.test/v1/", "wiremock-dev-key", false)]
    [InlineData(true, "http://localhost:9091/v1/", "test-api-key", false)]
    public async Task HttpMockRequiresDevelopmentLoopbackAndDummyKey(
        bool allowLocalHttp, string baseUrl, string apiKey, bool allowed)
    {
        var requests = 0;
        using var provider = CreateConfiguredProvider(baseUrl, (request, cancellationToken) =>
        {
            requests++;
            Assert.Equal(TheCatApiOptions.MockApiKey, Assert.Single(request.Headers.GetValues("x-api-key")));
            return Task.FromResult(JsonResponse("[]"));
        }, allowLocalHttp, apiKey);
        var client = provider.GetRequiredService<ITheCatApiClient>();

        if (allowed)
        {
            Assert.Empty(await client.GetAllBreedsAsync(CancellationToken.None));
            Assert.Equal(1, requests);
        }
        else
        {
            await Assert.ThrowsAsync<OptionsValidationException>(() => client.GetAllBreedsAsync(CancellationToken.None));
            Assert.Equal(0, requests);
        }
    }

    private static ServiceProvider CreateConfiguredProvider(
        string baseUrl, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler,
        bool allowLocalHttp = false, string apiKey = "test-api-key")
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TheCatApi:BaseUrl"] = baseUrl,
            ["TheCatApi:ApiKey"] = apiKey
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddExternalApiClients(configuration, allowLocalHttp);
        services.AddHttpClient<ITheCatApiClient, TheCatApiClient>()
            .ConfigurePrimaryHttpMessageHandler(() => new StubHttpMessageHandler(handler));
        return services.BuildServiceProvider();
    }

    private static HttpClient CreateHttpClient(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) =>
        new(new StubHttpMessageHandler(handler)) { BaseAddress = new Uri("https://api.thecatapi.com/v1/") };

    private static TheCatApiClient CreateClient(HttpClient httpClient) =>
        new(httpClient, Options.Create(new TheCatApiOptions { ApiKey = "test-api-key" }), NullLogger<TheCatApiClient>.Instance);

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static CatBreed CreateBreed(int index) => new() { Id = $"breed-{index}", Name = $"Breed {index}" };
}