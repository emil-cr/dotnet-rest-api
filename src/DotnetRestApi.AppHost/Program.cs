using Aspire.Hosting;

namespace org.company.apphost;

public static class Program
{
    public static void Main(string[] args)
    {
        Environment.SetEnvironmentVariable("ASPIRE_CONTAINER_RUNTIME", "podman");

        var builder = DistributedApplication.CreateBuilder(args);

        var postgres = builder.AddPostgres("postgres-server")
            .WithImageRegistry("docker.io")
            .WithImageTag("17")
            .WithDataVolume("dotnet-rest-api-postgres-data");
        var database = postgres.AddDatabase("catalog", "dotnet_rest_api");

        var api = builder.AddProject<Projects.DotnetRestApi>("api")
            .WithHttpEndpoint(port: 5000, name: "http")
            .WithReference(database, connectionName: "Postgres")
            .WaitFor(database)
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
            .WithEnvironment("Database__ApplyMigrations", "true");

        var catApiKey = builder.Configuration["TheCatApi:ApiKey"];
        if (!string.IsNullOrWhiteSpace(catApiKey))
        {
            var keyParameter = builder.AddParameter("cat-api-key", () => catApiKey, secret: true);
            api.WithEnvironment("TheCatApi__ApiKey", keyParameter);
        }

        var catApiBaseUrl = builder.Configuration["TheCatApi:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(catApiBaseUrl))
        {
            api.WithEnvironment("TheCatApi__BaseUrl", catApiBaseUrl);
        }

        builder.Build().Run();
    }
}