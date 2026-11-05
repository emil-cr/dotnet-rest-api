using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace org.company.external.TheCatApi;

public sealed class TheCatApiClient(
    HttpClient httpClient,
    IOptions<TheCatApiOptions> options,
    ILogger<TheCatApiClient> logger) : ITheCatApiClient
{
    public async Task<IReadOnlyList<CatBreed>> GetAllBreedsAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var apiKey = settings.ApiKey;
        var baseUrl = new Uri(settings.BaseUrl.EndsWith('/') ? settings.BaseUrl : settings.BaseUrl + "/");
        var breeds = new List<CatBreed>();
        var breedIds = new HashSet<string>(StringComparer.Ordinal);
        const int pageSize = 100;

        for (var page = 0; ; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                new Uri(baseUrl, $"breeds?limit={pageSize}&page={page}"));
            request.Headers.Add("x-api-key", apiKey);

            logger.LogDebug("Retrieving cat breed page {Page}", page);
            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var batch = await response.Content.ReadFromJsonAsync<List<CatBreed>>(cancellationToken)
                ?? throw new JsonException("The Cat API returned a null breed list.");
            var added = 0;
            foreach (var breed in batch)
            {
                if (breedIds.Add(breed.Id))
                {
                    breeds.Add(breed);
                    added++;
                }
            }

            if (batch.Count < pageSize || added == 0)
            {
                break;
            }
        }

        logger.LogInformation("Retrieved {BreedCount} cat breeds from The Cat API", breeds.Count);
        return breeds;
    }
}