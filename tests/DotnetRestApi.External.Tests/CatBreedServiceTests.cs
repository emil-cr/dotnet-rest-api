using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using org.company.business.Services;
using org.company.external.TheCatApi;
using Xunit;

namespace org.company.external.Tests;

public sealed class CatBreedServiceTests
{
    [Fact]
    public async Task MapsExternalBreedsAndForwardsCancellationToken()
    {
        using var cancellation = new CancellationTokenSource();
        var breed = new CatBreed
        {
            Id = "abys",
            Name = "Abyssinian",
            Description = "An active breed",
            Temperament = "Active",
            Origin = "Egypt",
            LifeSpan = "14 - 15",
            AdditionalData = new Dictionary<string, JsonElement>
            {
                ["weight"] = JsonSerializer.SerializeToElement(new { metric = "3 - 5" })
            }
        };
        var client = new StubTheCatApiClient(token =>
        {
            Assert.Equal(cancellation.Token, token);
            return Task.FromResult<IReadOnlyList<CatBreed>>([breed]);
        });
        var service = new CatBreedService(client, NullLogger<CatBreedService>.Instance);

        var result = Assert.Single(await service.GetAllAsync(cancellation.Token));

        Assert.Equal(breed.Id, result.Id);
        Assert.Equal(breed.Name, result.Name);
        Assert.Equal(breed.Description, result.Description);
        Assert.Equal(breed.Temperament, result.Temperament);
        Assert.Equal(breed.Origin, result.Origin);
        Assert.Equal(breed.LifeSpan, result.LifeSpan);
        Assert.Equal("3 - 5", result.AdditionalData!["weight"].GetProperty("metric").GetString());
    }

    [Fact]
    public async Task PropagatesExternalClientFailure()
    {
        var expected = new HttpRequestException("Upstream failed");
        var client = new StubTheCatApiClient(token => Task.FromException<IReadOnlyList<CatBreed>>(expected));
        var service = new CatBreedService(client, NullLogger<CatBreedService>.Instance);

        var actual = await Assert.ThrowsAsync<HttpRequestException>(() => service.GetAllAsync(CancellationToken.None));

        Assert.Same(expected, actual);
    }

    [Fact]
    public async Task PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var client = new StubTheCatApiClient(token => Task.FromCanceled<IReadOnlyList<CatBreed>>(token));
        var service = new CatBreedService(client, NullLogger<CatBreedService>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetAllAsync(cancellation.Token));
    }
}