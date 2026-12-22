
using Microsoft.AspNetCore.Http.HttpResults;
using org.company.api.Endpoints.v2.Models;
using org.company.business.Services;

namespace org.company.api.Endpoints.v2;

public static class CategoryEndpoints
{
    public static void MapCategoriesV2(this RouteGroupBuilder app)
    {
        var endpoints = app.MapGroup("/categories").WithTags("Categories");

        endpoints.MapGet("/", async (ICategoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken))
                .Select(category => new Category(category.Id, category.Name))
                .ToArray()))
            .Produces<Category[]>(StatusCodes.Status200OK)
            .WithName("GetCategoriesV2")
            .WithSummary("Get all categories V2.")
            .WithDescription("Returns every category with its unique identifier and name.");

        endpoints.MapGet("/{id:int}", async (
            int id, ICategoryService service, CancellationToken cancellationToken) =>
        {
            var category = await service.GetByIdAsync(id, cancellationToken);
            return TypedResults.Ok(new Category(category.Id, category.Name));
        })
            .WithName("GetCategoryByIdV2")
            .WithSummary("Get a category by ID V2.")
            .WithDescription("Returns the category with the specified identifier, or 404 if it does not exist.")
            .Produces<Category>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost("/", async Task<CreatedAtRoute<Category>> (
            CategoryRequest request, ICategoryService service, CancellationToken cancellationToken) =>
        {
            var category = await service.CreateAsync(request.DisplayName, cancellationToken);
            return TypedResults.CreatedAtRoute(
                new Category(category.Id, category.Name), "GetCategoryByIdV2", new { id = category.Id });
        })
            .WithName("CreateCategoryV2")
            .WithSummary("Create a category V2.")
            .WithDescription("Creates a category and returns it with a Location header pointing to the new resource. The display name is required and limited to 200 characters.")
            .ProducesValidationProblem();

        endpoints.MapPut("/{id:int}", async (
            int id, CategoryRequest request, ICategoryService service, CancellationToken cancellationToken) =>
        {
            var category = await service.UpdateAsync(id, request.DisplayName, cancellationToken);
            return TypedResults.Ok(new Category(category.Id, category.Name));
        })
            .WithName("UpdateCategoryV2")
            .WithSummary("Update a category V2.")
            .WithDescription("Replaces the display name of the specified category (required, up to 200 characters), or returns 404 if it does not exist.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapDelete("/{id:int}", async (
            int id, ICategoryService service, CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return TypedResults.NoContent();
        })
            .WithName("DeleteCategoryV2")
            .WithSummary("Delete a category V2.")
            .WithDescription("Deletes the specified category, or returns 404 if it does not exist.")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}