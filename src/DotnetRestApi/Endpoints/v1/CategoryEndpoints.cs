using Microsoft.AspNetCore.Http.HttpResults;
using org.company.api.Endpoints.v1.Models;
using org.company.business.Services;
using BusinessCategory = org.company.business.Models.Category;

namespace org.company.api.Endpoints.v1;

public static class CategoryEndpoints
{
    public static void MapCategories(this RouteGroupBuilder app)
    {
        var endpoints = app.MapGroup("/categories").WithTags("Categories");

        endpoints.MapGet("/", async (ICategoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken))
                .Select(category => new Category(category.Id, category.Name))
                .ToArray()))
            .Produces<Category[]>(StatusCodes.Status200OK)
            .WithName("GetCategories")
            .WithSummary("Get all categories.")
            .WithDescription("Returns every category with its unique identifier and name.");

        endpoints.MapGet("/{id:int}", async (
            int id, ICategoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.GetByIdAsync(id, cancellationToken))))
            .WithName("GetCategoryById")
            .WithSummary("Get a category by ID.")
            .WithDescription("Returns the category with the specified identifier, or 404 if it does not exist.")
            .Produces<Category>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost("/", async Task<CreatedAtRoute<Category>> (
            CategoryRequest request, ICategoryService service, CancellationToken cancellationToken) =>
        {
            var category = await service.CreateAsync(request.Name, cancellationToken);
            return TypedResults.CreatedAtRoute(
                new Category(category.Id, category.Name), "GetCategoryById", new { id = category.Id });
        })
            .WithName("CreateCategory")
            .WithSummary("Create a category.")
            .WithDescription("Creates a category and returns it with a Location header pointing to the new resource. The name is required and limited to 200 characters.")
            .ProducesValidationProblem();

        endpoints.MapPut("/{id:int}", async (
            int id, CategoryRequest request, ICategoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateAsync(id, request.Name, cancellationToken))))
            .WithName("UpdateCategory")
            .WithSummary("Update a category.")
            .WithDescription("Replaces the name of the specified category (required, up to 200 characters), or returns 404 if it does not exist.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapDelete("/{id:int}", async (
            int id, ICategoryService service, CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return TypedResults.NoContent();
        })
            .WithName("DeleteCategory")
            .WithSummary("Delete a category.")
            .WithDescription("Deletes the specified category, or returns 404 if it does not exist.")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static Category ToResponse(BusinessCategory category) =>
        new(category.Id, category.Name);
}