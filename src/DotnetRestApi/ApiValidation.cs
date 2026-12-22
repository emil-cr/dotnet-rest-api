namespace org.company.api;

public static class ApiValidation
{
    public static void AddApiValidation(this IServiceCollection services) =>
        services.AddValidation();
}
