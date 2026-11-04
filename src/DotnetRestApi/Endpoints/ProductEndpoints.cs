using Microsoft.AspNetCore.Http.HttpResults;
using org.company.api.Models;
using org.company.business.Services;
using BusinessProduct = org.company.business.Models.Product;

namespace org.company.api.Endpoints;

public static class ProductEndpoints
{
    public static void MapProducts(this WebApplication app)
    {
        var endpoints = app.MapGroup("/api/products").WithTags("Products");

        endpoints.MapGet("/", async (IProductService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken)).Select(ToResponse).ToArray()))
            .WithName("GetProducts")
            .WithSummary("Get all products.");

        endpoints.MapGet("/{id:int}", async Task<Results<Ok<Product>, NotFound>> (int id, IProductService service, CancellationToken cancellationToken) =>
            await service.GetByIdAsync(id, cancellationToken) is { } product
                ? TypedResults.Ok(ToResponse(product))
                : TypedResults.NotFound())
            .WithName("GetProductById")
            .WithSummary("Get a product by ID.");
    }

    private static Product ToResponse(BusinessProduct product) =>
        new(product.Id, product.Name, product.Price);
}