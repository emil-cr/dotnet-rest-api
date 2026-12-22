using Microsoft.Extensions.Logging;
using org.company.business.Exceptions;
using org.company.business.Models;
using org.company.data.Repositories;

namespace org.company.business.Services;

public sealed class CategoryService(ICategoryRepository repository, ILogger<CategoryService> logger) : ICategoryService
{
    public async Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving all categories");
        var categories = await repository.GetCategoriesAsync(cancellationToken);
        logger.LogInformation("Retrieved {CategoryCount} categories", categories.Count);
        return categories.Select(category => new Category(category.Id, category.Name)).ToArray();
    }

    public async Task<Category> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving category {CategoryId}", id);
        var category = await repository.GetCategoryByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Category", id);

        logger.LogInformation("Retrieved category {CategoryId}", id);
        return new Category(category.Id, category.Name);
    }

    public async Task<Category> CreateAsync(string name, CancellationToken cancellationToken)
    {
        var category = await repository.AddCategoryAsync(name, cancellationToken);
        logger.LogInformation("Created category {CategoryId}", category.Id);
        return new Category(category.Id, category.Name);
    }

    public async Task<Category> UpdateAsync(int id, string name, CancellationToken cancellationToken)
    {
        var category = await repository.UpdateCategoryAsync(id, name, cancellationToken)
            ?? throw new NotFoundException("Category", id);

        logger.LogInformation("Updated category {CategoryId}", id);
        return new Category(category.Id, category.Name);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (!await repository.DeleteCategoryAsync(id, cancellationToken))
        {
            throw new NotFoundException("Category", id);
        }

        logger.LogInformation("Deleted category {CategoryId}", id);
    }
}