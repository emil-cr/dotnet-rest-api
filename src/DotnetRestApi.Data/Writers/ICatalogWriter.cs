using org.company.data.Entities;

namespace org.company.data.Writers;

public interface ICatalogWriter
{
    Task<ProductEntity> AddProductAsync(string name, decimal price, string email, CancellationToken cancellationToken);
    Task<ProductEntity?> UpdateProductAsync(int id, string name, decimal price, string email, CancellationToken cancellationToken);
    Task<bool> DeleteProductAsync(int id, CancellationToken cancellationToken);
    Task<CategoryEntity> AddCategoryAsync(string name, CancellationToken cancellationToken);
    Task<CategoryEntity?> UpdateCategoryAsync(int id, string name, CancellationToken cancellationToken);
    Task<bool> DeleteCategoryAsync(int id, CancellationToken cancellationToken);
    Task<ProjectEntity> AddProjectAsync(string name, string description, CancellationToken cancellationToken);
    Task<ProjectEntity?> UpdateProjectAsync(int id, string name, string description, CancellationToken cancellationToken);
    Task<bool> DeleteProjectAsync(int id, CancellationToken cancellationToken);
}
