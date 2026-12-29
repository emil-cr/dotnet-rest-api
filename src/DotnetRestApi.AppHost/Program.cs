using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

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

        builder.AddDotnetProject("api", "../DotnetRestApi/DotnetRestApi.csproj")
            .WithEnvironment("Authentication__Authority", ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/catalog"))
            .WithEnvironment("Authentication__Audience", "catalog-api")
            .WaitFor(keycloak)
            .WithHttpEndpoint(port: 5000, name: "http")
            .WithReference(database, connectionName: "Postgres")
            .WaitFor(database)
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
            .WithEnvironment("Database__ApplyMigrations", "true");

        builder.Build().Run();
    }
}