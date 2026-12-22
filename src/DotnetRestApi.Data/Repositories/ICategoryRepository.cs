using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface ICategoryRepository
{
    Task<IReadOnlyList<CategoryEntity>> GetCategoriesAsync(CancellationToken cancellationToken);
    Task<CategoryEntity?> GetCategoryByIdAsync(int id, CancellationToken cancellationToken);
    Task<CategoryEntity> AddCategoryAsync(string name, CancellationToken cancellationToken);
    Task<CategoryEntity?> UpdateCategoryAsync(int id, string name, CancellationToken cancellationToken);
    Task<bool> DeleteCategoryAsync(int id, CancellationToken cancellationToken);
}
