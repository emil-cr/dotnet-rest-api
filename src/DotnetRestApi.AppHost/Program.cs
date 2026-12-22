using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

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

        var keycloak = builder.AddKeycloak("keycloak", 8080)
            .WithDataVolume("dotnet-rest-api-keycloak-data")
            .WithRealmImport("Keycloak");

        var api = builder.AddProject<Projects.DotnetRestApi>("api")
            .WithEnvironment("Authentication__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/catalog"))
            .WithEnvironment("Authentication__Audience", "catalog-api")
            .WaitFor(keycloak)
            .WithHttpEndpoint(port: 5000, name: "http")
            .WithReference(database, connectionName: "Postgres")
            .WaitFor(database)
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
            .WithEnvironment("Database__ApplyMigrations", "true");

        var useWireMock = builder.Environment.IsDevelopment()
            && builder.Configuration.GetValue("TheCatApi:UseWireMock", true);
        if (useWireMock)
        {
            var scenario = builder.Configuration["TheCatApi:MockScenario"] ?? "success";
            var mappingDirectory = scenario switch
            {
                "success" or "unauthorized" or "server-error" or "timeout" => $"WireMock/{scenario}",
                _ => throw new InvalidOperationException("Unknown TheCatApi:MockScenario. Use success, unauthorized, server-error, or timeout.")
            };

            var wireMock = builder.AddContainer("cat-api-mock", "docker.io/sheyenrath/wiremock.net", "2.20.0")
                .WithHttpEndpoint(port: 9091, targetPort: 80, name: "http")
                .WithBindMount(mappingDirectory, "/app/__admin/mappings", isReadOnly: true)
                .WithArgs("--ReadStaticMappings", "true")
                .WithHttpHealthCheck("/__admin/mappings", endpointName: "http");

            api.WithEnvironment("TheCatApi__BaseUrl", ReferenceExpression.Create($"{wireMock.GetEndpoint("http")}/v1/"))
                .WithEnvironment("TheCatApi__ApiKey", "wiremock-dev-key")
                .WaitFor(wireMock);
        }
        else
        {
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
        }

        builder.Build().Run();
    }
}