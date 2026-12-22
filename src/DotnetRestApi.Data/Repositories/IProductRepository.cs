using org.company.data.Entities;

namespace org.company.data.Repositories;

public interface IProductRepository
{
    Task<IReadOnlyList<ProductEntity>> GetProductsAsync(CancellationToken cancellationToken);
    Task<ProductEntity?> GetProductByIdAsync(int id, CancellationToken cancellationToken);
    Task<ProductEntity> AddProductAsync(string name, decimal price, string email, CancellationToken cancellationToken);
    Task<ProductEntity?> UpdateProductAsync(int id, string name, decimal price, string email, CancellationToken cancellationToken);
    Task<bool> DeleteProductAsync(int id, CancellationToken cancellationToken);
}