using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using org.company.business.Services;
using org.company.data;
using org.company.external;

namespace org.company.business;

public static class BusinessRegistration
{
    public static IServiceCollection AddBusinessServices(this IServiceCollection services, string connectionString)
    {
        services.AddDataAccess(connectionString);
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<ISprintService, SprintService>();

        return services;
    }

    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }

    public static IServiceCollection AddCatBreedServices(
        this IServiceCollection services, IConfiguration configuration, bool allowLocalHttp = false)
    {
        services.AddExternalApiClients(configuration, allowLocalHttp);
        services.AddScoped<ICatBreedService, CatBreedService>();

        return services;
    }
}