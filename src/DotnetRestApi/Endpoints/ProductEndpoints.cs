using Microsoft.AspNetCore.Http.HttpResults;
using org.company.api.Models;

namespace org.company.api.Endpoints;

public static class ProductEndpoints
{
    public static void MapProducts(this WebApplication app)
    {
        Product[] products =
        [
            new(1, "Notebook", 4.99m),
            new(2, "Pen", 1.49m),
            new(3, "Desk Lamp", 24.99m)
        ];

        var endpoints = app.MapGroup("/api/products").WithTags("Products");

        endpoints.MapGet("/", (CancellationToken cancellationToken) => TypedResults.Ok(products))
            .WithName("GetProducts")
            .WithSummary("Get all products.");

        endpoints.MapGet("/{id:int}", Results<Ok<Product>, NotFound> (int id, CancellationToken cancellationToken) =>
            products.FirstOrDefault(product => product.Id == id) is { } product
                ? TypedResults.Ok(product)
                : TypedResults.NotFound())
            .WithName("GetProductById")
            .WithSummary("Get a product by ID.");
    }
}