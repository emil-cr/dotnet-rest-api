namespace org.company.external.TheCatApi;

public interface ITheCatApiClient
{
    Task<IReadOnlyList<CatBreed>> GetAllBreedsAsync(CancellationToken cancellationToken);
}