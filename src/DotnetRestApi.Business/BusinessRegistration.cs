using Microsoft.Extensions.DependencyInjection;
using org.company.business.Services;
using org.company.data;

namespace org.company.business;

public static class BusinessRegistration
{
    public static IServiceCollection AddBusinessServices(this IServiceCollection services, string connectionString)
    {
        services.AddDataAccess(connectionString);
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICategoryService, CategoryService>();

        return services;
    }
}