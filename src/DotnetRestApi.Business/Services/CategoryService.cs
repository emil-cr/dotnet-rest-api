using org.company.business.Models;
using org.company.data.Readers;

namespace org.company.business.Services;

public sealed class CategoryService(ICatalogReader reader) : ICategoryService
{
    public async Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken cancellationToken)
    {
        var categories = await reader.GetCategoriesAsync(cancellationToken);
        return categories.Select(category => new Category(category.Id, category.Name)).ToArray();
    }
}