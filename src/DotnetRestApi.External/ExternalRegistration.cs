using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using org.company.external.TheCatApi;

namespace org.company.external;

public static class ExternalRegistration
{
    public static IServiceCollection AddExternalApiClients(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TheCatApiOptions>()
            .Configure(options =>
            {
                options.ApiKey = configuration["TheCatApi:ApiKey"] ?? string.Empty;
                options.BaseUrl = configuration["TheCatApi:BaseUrl"] ?? options.BaseUrl;
            })
            .Validate(options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps
                && string.IsNullOrEmpty(uri.UserInfo)
                && string.IsNullOrEmpty(uri.Query)
                && string.IsNullOrEmpty(uri.Fragment),
                "TheCatApi:BaseUrl must be an absolute HTTPS URL without credentials, query, or fragment.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.ApiKey)
                && !options.ApiKey.Contains('\r') && !options.ApiKey.Contains('\n'),
                "TheCatApi:ApiKey must contain a valid API key.");

        services.AddHttpClient<ITheCatApiClient, TheCatApiClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        }).RedactLoggedHeaders(["x-api-key", "Authorization"]);

        return services;
    }
}