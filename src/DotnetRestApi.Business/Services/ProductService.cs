using org.company.business.Models;
using org.company.data.Readers;

namespace org.company.business.Services;

public sealed class ProductService(ICatalogReader reader) : IProductService
{
    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken)
    {
        var products = await reader.GetProductsAsync(cancellationToken);
        return products.Select(product => new Product(product.Id, product.Name, product.Price)).ToArray();
    }

    public async Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var product = await reader.GetProductByIdAsync(id, cancellationToken);
        return product is null ? null : new Product(product.Id, product.Name, product.Price);
    }
}