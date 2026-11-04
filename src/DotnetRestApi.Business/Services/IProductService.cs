using org.company.business.Models;

namespace org.company.business.Services;

public interface IProductService
{
    IReadOnlyList<Product> GetAll();
    Product? GetById(int id);
}