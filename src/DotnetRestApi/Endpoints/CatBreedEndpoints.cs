using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using org.company.api.Models;
using org.company.business.Services;

namespace org.company.api.Endpoints;

public static class CatBreedEndpoints
{
    public static void MapCatBreeds(this WebApplication app)
    {
        app.MapGet("/api/cat-breeds", GetAllAsync)
            .WithTags("Cat Breeds")
            .WithName("GetCatBreeds")
            .WithSummary("Get all cat breeds from The Cat API.")
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
    }

    private static async Task<Results<Ok<IReadOnlyList<CatBreed>>, ProblemHttpResult>> GetAllAsync(
        ICatBreedService service,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger(typeof(CatBreedEndpoints).FullName!);
        try
        {
            var breeds = await service.GetAllAsync(cancellationToken);
            IReadOnlyList<CatBreed> response = breeds.Select(breed => new CatBreed
            {
                Id = breed.Id,
                Name = breed.Name,
                Description = breed.Description,
                Temperament = breed.Temperament,
                Origin = breed.Origin,
                LifeSpan = breed.LifeSpan,
                AdditionalData = breed.AdditionalData
            }).ToArray();

            return TypedResults.Ok(response);
        }
        catch (OptionsValidationException)
        {
            logger.LogWarning("The Cat API client is not configured");
            return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Cat breeds service is not configured.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The Cat API request timed out");
            return TypedResults.Problem(statusCode: StatusCodes.Status504GatewayTimeout,
                title: "The Cat API request timed out.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning("The Cat API request failed with upstream HTTP status {StatusCode}", exception.StatusCode);
            return TypedResults.Problem(statusCode: StatusCodes.Status502BadGateway,
                title: "The Cat API request failed.");
        }
        catch (JsonException)
        {
            logger.LogWarning("The Cat API returned an invalid breed response");
            return TypedResults.Problem(statusCode: StatusCodes.Status502BadGateway,
                title: "The Cat API returned an invalid response.");
        }
    }
}