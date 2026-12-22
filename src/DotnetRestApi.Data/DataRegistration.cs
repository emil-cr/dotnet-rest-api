using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using org.company.data.Readers;
using org.company.data.Writers;

namespace org.company.data;

public static class DataRegistration
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<ICatalogReader, CatalogReader>();
        services.AddScoped<ICatalogWriter, CatalogWriter>();

        return services;
    }
}