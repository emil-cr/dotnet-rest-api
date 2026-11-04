using org.company.api.Models;

namespace org.company.api.Endpoints;

public static class CategoryEndpoints
{
    public static void MapCategories(this WebApplication app)
    {
        Category[] categories =
        [
            new(1, "Stationery"),
            new(2, "Lighting")
        ];

        var endpoints = app.MapGroup("/api/categories").WithTags("Categories");

        endpoints.MapGet("/", (CancellationToken cancellationToken) => TypedResults.Ok(categories))
            .WithName("GetCategories")
            .WithSummary("Get all categories.");
    }
}