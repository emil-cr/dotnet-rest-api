using Microsoft.Extensions.Logging;
using org.company.business.Models;
using ITheCatApiClient = org.company.external.TheCatApi.ITheCatApiClient;

namespace org.company.business.Services;

public sealed class CatBreedService(ITheCatApiClient client, ILogger<CatBreedService> logger) : ICatBreedService
{
    public async Task<IReadOnlyList<CatBreed>> GetAllAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving cat breeds through the external API client");
        var breeds = await client.GetAllBreedsAsync(cancellationToken);
        var result = breeds.Select(breed => new CatBreed
        {
            Id = breed.Id,
            Name = breed.Name,
            Description = breed.Description,
            Temperament = breed.Temperament,
            Origin = breed.Origin,
            LifeSpan = breed.LifeSpan,
            AdditionalData = breed.AdditionalData
        }).ToArray();

        logger.LogInformation("Retrieved {BreedCount} cat breeds", result.Length);
        return result;
    }
}