using Microsoft.Extensions.Logging;
using org.company.business.Models;
using org.company.data.Readers;

namespace org.company.business.Services;

public sealed class ProductService(ICatalogReader reader, ILogger<ProductService> logger) : IProductService
{
    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving all products");
        var products = await reader.GetProductsAsync(cancellationToken);
        logger.LogInformation("Retrieved {ProductCount} products", products.Count);
        return products.Select(product => new Product(product.Id, product.Name, product.Price)).ToArray();
    }

    public async Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving product {ProductId}", id);
        var product = await reader.GetProductByIdAsync(id, cancellationToken);
        if (product is null)
        {
            logger.LogInformation("Product {ProductId} was not found", id);
            return null;
        }

        logger.LogInformation("Retrieved product {ProductId}", id);
        return new Product(product.Id, product.Name, product.Price);
    }
}