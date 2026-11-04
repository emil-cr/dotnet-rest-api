using org.company.business.Models;

namespace org.company.business.Services;

public sealed class ProductService : IProductService
{
    private static readonly IReadOnlyList<Product> Products = Array.AsReadOnly<Product>(
    [
        new(1, "Notebook", 4.99m),
        new(2, "Pen", 1.49m),
        new(3, "Desk Lamp", 24.99m)
    ]);

    public IReadOnlyList<Product> GetAll() => Products;

    public Product? GetById(int id) => Products.FirstOrDefault(product => product.Id == id);
}