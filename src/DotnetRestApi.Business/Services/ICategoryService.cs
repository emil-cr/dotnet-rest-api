using org.company.business.Models;

namespace org.company.business.Services;

public interface ICategoryService
{
    IReadOnlyList<Category> GetAll();
}