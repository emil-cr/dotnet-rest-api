using Microsoft.Extensions.Logging;
using org.company.business.Models;
using org.company.data.Readers;

namespace org.company.business.Services;

public sealed class CategoryService(ICatalogReader reader, ILogger<CategoryService> logger) : ICategoryService
{
    public async Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken cancellationToken)
    {
        logger.LogDebug("Retrieving all categories");
        var categories = await reader.GetCategoriesAsync(cancellationToken);
        logger.LogInformation("Retrieved {CategoryCount} categories", categories.Count);
        return categories.Select(category => new Category(category.Id, category.Name)).ToArray();
    }
}