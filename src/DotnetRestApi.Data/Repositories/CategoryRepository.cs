using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using org.company.data.Entities;

namespace org.company.data.Repositories;

public sealed class CategoryRepository(CatalogDbContext context, ILogger<CategoryRepository> logger) : ICategoryRepository
{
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

    public async Task<CategoryEntity> AddCategoryAsync(string name, CancellationToken cancellationToken)
    {
        var category = new CategoryEntity { Name = name };
        context.Categories.Add(category);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogDebug("Inserted category {CategoryId} into PostgreSQL", category.Id);
        return category;
    }

    public async Task<CategoryEntity?> UpdateCategoryAsync(int id, string name, CancellationToken cancellationToken)
    {
        var category = await context.Categories.SingleOrDefaultAsync(category => category.Id == id, cancellationToken);
        if (category is null)
        {
            return null;
        }

        category.Name = name;
        await context.SaveChangesAsync(cancellationToken);
        logger.LogDebug("Updated category {CategoryId} in PostgreSQL", id);
        return category;
    }

    public async Task<bool> DeleteCategoryAsync(int id, CancellationToken cancellationToken)
    {
        var deleted = await context.Categories.Where(category => category.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        logger.LogDebug("PostgreSQL category delete for {CategoryId} removed {RowCount} rows", id, deleted);
        return deleted > 0;
    }
}
