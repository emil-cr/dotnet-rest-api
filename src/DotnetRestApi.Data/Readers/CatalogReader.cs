using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using org.company.data.Entities;

namespace org.company.data.Readers;

public sealed class CatalogReader(CatalogDbContext context, ILogger<CatalogReader> logger) : ICatalogReader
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

    public async Task<IReadOnlyList<CategoryEntity>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Querying categories from PostgreSQL");
        var categories = await context.Categories.AsNoTracking()
            .OrderBy(category => category.Id)
            .ToListAsync(cancellationToken);
        logger.LogDebug("PostgreSQL returned {CategoryCount} categories", categories.Count);
        return categories;
    }

    public async Task<CategoryEntity?> GetCategoryByIdAsync(int id, CancellationToken cancellationToken)
    {
        logger.LogDebug("Querying category {CategoryId} from PostgreSQL", id);
        var category = await context.Categories.AsNoTracking()
            .SingleOrDefaultAsync(category => category.Id == id, cancellationToken);
        logger.LogDebug("PostgreSQL category lookup for {CategoryId} completed with Found={Found}", id, category is not null);
        return category;
    }
}