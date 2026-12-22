using org.company.data.Entities;

namespace org.company.data.Readers;

public interface ICatalogReader
{
    Task<IReadOnlyList<ProductEntity>> GetProductsAsync(CancellationToken cancellationToken);
    Task<ProductEntity?> GetProductByIdAsync(int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CategoryEntity>> GetCategoriesAsync(CancellationToken cancellationToken);
    Task<CategoryEntity?> GetCategoryByIdAsync(int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken);
    Task<ProjectEntity?> GetProjectByIdAsync(int id, CancellationToken cancellationToken);
}