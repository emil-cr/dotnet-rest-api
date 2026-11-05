using org.company.external.TheCatApi;

namespace org.company.external.Tests;

internal sealed class StubTheCatApiClient(
    Func<CancellationToken, Task<IReadOnlyList<CatBreed>>> handler) : ITheCatApiClient
{
    public Task<IReadOnlyList<CatBreed>> GetAllBreedsAsync(CancellationToken cancellationToken) =>
        handler(cancellationToken);
}