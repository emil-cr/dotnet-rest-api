using org.company.business.Models;

namespace org.company.business.Services;

public interface IProductService
{
    Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken);
    Task<Product> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<Product> CreateAsync(string name, decimal price, string email, CancellationToken cancellationToken);
    Task<Product> UpdateAsync(int id, string name, decimal price, string email, CancellationToken cancellationToken);
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}