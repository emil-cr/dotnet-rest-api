using Microsoft.EntityFrameworkCore;
using org.company.data.Entities;

namespace org.company.data.Readers;

public sealed class CatalogReader(CatalogDbContext context) : ICatalogReader
{
    public async Task<IReadOnlyList<ProductEntity>> GetProductsAsync(CancellationToken cancellationToken) =>
        await context.Products.AsNoTracking()
            .OrderBy(product => product.Id)
            .ToListAsync(cancellationToken);

    public Task<ProductEntity?> GetProductByIdAsync(int id, CancellationToken cancellationToken) =>
        context.Products.AsNoTracking()
            .SingleOrDefaultAsync(product => product.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CategoryEntity>> GetCategoriesAsync(CancellationToken cancellationToken) =>
        await context.Categories.AsNoTracking()
            .OrderBy(category => category.Id)
            .ToListAsync(cancellationToken);
}