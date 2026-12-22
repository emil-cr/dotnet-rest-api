using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using org.company.api.Authorization;
using org.company.api.Endpoints.v1.Models;
using org.company.business.Services;
using BusinessProduct = org.company.business.Models.Product;

namespace org.company.api.Endpoints.v1;

public static class ProductEndpoints
{
    public static void MapProducts(this RouteGroupBuilder app){
        var endpoints = app.MapGroup("/products").WithTags("Products");

        endpoints.MapGet("/", async (IProductService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken)).Select(ToResponse).ToArray()))
            .WithName($"GetProducts")
            .WithSummary("Get all products.")
            .WithDescription("Returns every product with its unique identifier, name, and price. Requires a valid bearer token; returns 401 if the token is missing, invalid, or expired.")
            .Produces<Product[]>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        endpoints.MapGet("/{id:int}", async (int id, IProductService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.GetByIdAsync(id, cancellationToken))))
            .WithName($"GetProductById")
            .WithSummary("Get a product by ID.")
            .WithDescription("Returns the product with the specified identifier, or 404 if it does not exist. Requires a valid bearer token; returns 401 if the token is missing, invalid, or expired.")
            .Produces<Product>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        endpoints.MapPost("/", async Task<CreatedAtRoute<Product>> (
            ProductRequest request, ClaimsPrincipal user, IProductService service, CancellationToken cancellationToken) =>
        {
            var product = await service.CreateAsync(request.Name, request.Price, ProductAuthorization.GetRequiredEmail(user), cancellationToken);
            return TypedResults.CreatedAtRoute(ToResponse(product), "GetProductById", new { id = product.Id });
        })
            .WithName("CreateProduct")
            .WithSummary("Create a product.")
            .WithDescription("Creates a product and returns it with a Location header pointing to the new resource. The name is required (up to 200 characters) and the price must not be negative. Sets createdBy and changedBy from the token's email claim, not the request body. Returns 409 if a product with the same name already exists (case-insensitive). Requires a valid bearer token; returns 401 if the token is missing, invalid, or expired, or 403 if it has no email claim.")
            .RequireAuthorization(ProductAuthorization.WritePolicy)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        endpoints.MapPut("/{id:int}", async (
            int id, ProductRequest request, ClaimsPrincipal user, IProductService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateAsync(id, request.Name, request.Price, ProductAuthorization.GetRequiredEmail(user), cancellationToken))))
            .WithName("UpdateProduct")
            .WithSummary("Update a product.")
            .WithDescription("Replaces the name (required, up to 200 characters) and price (not negative) of the specified product, or returns 404 if it does not exist. Sets changedBy from the token's email claim and preserves createdBy. Returns 409 if another product has the same name (case-insensitive). Requires a valid bearer token; returns 401 if the token is missing, invalid, or expired, or 403 if it has no email claim.")
            .RequireAuthorization(ProductAuthorization.WritePolicy)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        endpoints.MapDelete("/{id:int}", async (
            int id, IProductService service, CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return TypedResults.NoContent();
        })
            .WithName("DeleteProduct")
            .WithSummary("Delete a product.")
            .WithDescription("Deletes the specified product, or returns 404 if it does not exist. Requires a valid bearer token; returns 401 if the token is missing, invalid, or expired.")
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    private static Product ToResponse(BusinessProduct product) =>
        new(product.Id, product.Name, product.Price, product.CreatedBy, product.ChangedBy);
}