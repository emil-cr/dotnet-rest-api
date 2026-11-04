using org.company.api.Models;
using org.company.business.Services;

namespace org.company.api.Endpoints;

public static class CategoryEndpoints
{
    public static void MapCategories(this WebApplication app)
    {
        var endpoints = app.MapGroup("/api/categories").WithTags("Categories");

        endpoints.MapGet("/", (ICategoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(service.GetAll()
                .Select(category => new Category(category.Id, category.Name))
                .ToArray()))
            .WithName("GetCategories")
            .WithSummary("Get all categories.");
    }
}