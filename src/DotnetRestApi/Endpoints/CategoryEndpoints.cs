using org.company.api.Models;
using org.company.business.Services;

namespace org.company.api.Endpoints;

public static class CategoryEndpoints
{
    public static void MapCategories(this WebApplication app)
    {
        var endpoints = app.MapGroup("/api/categories").WithTags("Categories");

        endpoints.MapGet("/", async (ICategoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken))
                .Select(category => new Category(category.Id, category.Name))
                .ToArray()))
            .WithName("GetCategories")
            .WithSummary("Get all categories.");
    }
}