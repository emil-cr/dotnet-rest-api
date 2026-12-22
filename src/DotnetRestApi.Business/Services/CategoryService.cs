using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Readers;
using org.company.data.Writers;

namespace org.company.business.Services;

public sealed class CategoryService(ICatalogReader reader, ICatalogWriter writer, ILogger<CategoryService> logger) : ICategoryService
{
    public async Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving all categories");
        var categories = await reader.GetCategoriesAsync(cancellationToken);
        logger.LogInformation("Retrieved {CategoryCount} categories", categories.Count);
        return categories.Select(category => new Category(category.Id, category.Name)).ToArray();
    }

    public async Task<Category> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving category {CategoryId}", id);
        var category = await reader.GetCategoryByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Category", id);

        logger.LogInformation("Retrieved category {CategoryId}", id);
        return new Category(category.Id, category.Name);
    }

    public async Task<Category> CreateAsync(string name, CancellationToken cancellationToken)
    {
        var category = await writer.AddCategoryAsync(name, cancellationToken);
        logger.LogInformation("Created category {CategoryId}", category.Id);
        return new Category(category.Id, category.Name);
    }

    public async Task<Category> UpdateAsync(int id, string name, CancellationToken cancellationToken)
    {
        var category = await writer.UpdateCategoryAsync(id, name, cancellationToken)
            ?? throw new NotFoundException("Category", id);

        logger.LogInformation("Updated category {CategoryId}", id);
        return new Category(category.Id, category.Name);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (!await writer.DeleteCategoryAsync(id, cancellationToken))
        {
            throw new NotFoundException("Category", id);
        }

        logger.LogInformation("Deleted category {CategoryId}", id);
    }
}