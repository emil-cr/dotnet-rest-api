using org.company.business.Models;

namespace org.company.business.Services;

public interface ICatBreedService
{
    Task<IReadOnlyList<CatBreed>> GetAllAsync(CancellationToken cancellationToken);
}