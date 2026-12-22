using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Exceptions;
using org.company.data.Repositories;

namespace org.company.business.Services;

public sealed class ProductService(IProductRepository repository, ILogger<ProductService> logger) : IProductService
{
    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving all products");
        var products = await repository.GetProductsAsync(cancellationToken);
        logger.LogInformation("Retrieved {ProductCount} products", products.Count);
        return products.Select(product => new Product(product.Id, product.Name, product.Price, product.CreatedBy, product.ChangedBy)).ToArray();
    }

    public async Task<Product> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving product {ProductId}", id);
        var product = await repository.GetProductByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Product", id);

        logger.LogInformation("Retrieved product {ProductId}", id);
        return new Product(product.Id, product.Name, product.Price, product.CreatedBy, product.ChangedBy);
    }

    public async Task<Product> CreateAsync(string name, decimal price, string email, CancellationToken cancellationToken)
    {
        try
        {
            var product = await repository.AddProductAsync(name, price, email, cancellationToken);
            logger.LogInformation("Created product {ProductId}", product.Id);
            return new Product(product.Id, product.Name, product.Price, product.CreatedBy, product.ChangedBy);
        }
        catch (DuplicateProductNameException exception)
        {
            throw new ConflictException("A product with the same name already exists.", exception);
        }
    }

    public async Task<Product> UpdateAsync(int id, string name, decimal price, string email, CancellationToken cancellationToken)
    {
        try
        {
            var product = await repository.UpdateProductAsync(id, name, price, email, cancellationToken)
                ?? throw new NotFoundException("Product", id);

            logger.LogInformation("Updated product {ProductId}", id);
            return new Product(product.Id, product.Name, product.Price, product.CreatedBy, product.ChangedBy);
        }
        catch (DuplicateProductNameException exception)
        {
            throw new ConflictException("A product with the same name already exists.", exception);
        }
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteProductAsync(id, cancellationToken))
        {
            throw new NotFoundException("Product", id);
        }

        logger.LogInformation("Deleted product {ProductId}", id);
    }
}