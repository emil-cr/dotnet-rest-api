using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using org.company.data.Repositories;

namespace org.company.data;

public static class DataRegistration
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<CatalogDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<ISprintRepository, SprintRepository>();
        services.AddScoped<IStoryRepository, StoryRepository>();

        return services;
    }
}