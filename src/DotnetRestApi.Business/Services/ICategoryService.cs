using org.company.business.Models;

namespace org.company.business.Services;

public interface ICategoryService
{
    Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken cancellationToken);
    Task<Category> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<Category> CreateAsync(string name, CancellationToken cancellationToken);
    Task<Category> UpdateAsync(int id, string name, CancellationToken cancellationToken);
    Task DeleteAsync(int id, CancellationToken cancellationToken);
}