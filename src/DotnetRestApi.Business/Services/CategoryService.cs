using org.company.business.Models;

namespace org.company.business.Services;

public sealed class CategoryService : ICategoryService
{
    private static readonly IReadOnlyList<Category> Categories = Array.AsReadOnly<Category>(
    [
        new(1, "Stationery"),
        new(2, "Lighting")
    ]);

    public IReadOnlyList<Category> GetAll() => Categories;
}