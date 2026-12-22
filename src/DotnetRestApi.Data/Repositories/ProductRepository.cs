using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using org.company.data.Entities;
using org.company.data.Exceptions;

namespace org.company.data.Repositories;

public sealed class ProductRepository(CatalogDbContext context, ILogger<ProductRepository> logger) : IProductRepository
{
    public async Task<IReadOnlyList<ProductEntity>> GetProductsAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Querying products from PostgreSQL");
        var products = await context.Products.AsNoTracking()
            .OrderBy(product => product.Id)
            .ToListAsync(cancellationToken);
        logger.LogDebug("PostgreSQL returned {ProductCount} products", products.Count);
        return products;
    }

    public async Task<ProductEntity?> GetProductByIdAsync(int id, CancellationToken cancellationToken)
    {
        logger.LogDebug("Querying product {ProductId} from PostgreSQL", id);
        var product = await context.Products.AsNoTracking()
            .SingleOrDefaultAsync(product => product.Id == id, cancellationToken);
        logger.LogDebug("PostgreSQL product lookup for {ProductId} completed with Found={Found}", id, product is not null);
        return product;
    }

    public async Task<ProductEntity> AddProductAsync(string name, decimal price, string email, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var product = new ProductEntity { Name = name, Price = price, CreatedBy = email, ChangedBy = email };
        context.Products.Add(product);
        await SaveProductChangesAsync(cancellationToken);
        logger.LogDebug("Inserted product {ProductId} into PostgreSQL", product.Id);
        return product;
    }

    public async Task<ProductEntity?> UpdateProductAsync(
        int id, string name, decimal price, string email, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var product = await context.Products.SingleOrDefaultAsync(product => product.Id == id, cancellationToken);
        if (product is null)
        {
            return null;
        }

        product.Name = name;
        product.Price = price;
        product.ChangedBy = email;
        await SaveProductChangesAsync(cancellationToken);
        logger.LogDebug("Updated product {ProductId} in PostgreSQL", id);
        return product;
    }

    public async Task<bool> DeleteProductAsync(int id, CancellationToken cancellationToken)
    {
        var deleted = await context.Products.Where(product => product.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        logger.LogDebug("PostgreSQL product delete for {ProductId} removed {RowCount} rows", id, deleted);
        return deleted > 0;
    }

    private async Task SaveProductChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CatalogDbContext.ProductNameUniqueIndex
            })
        {
            throw new DuplicateProductNameException(exception);
        }
    }
}
