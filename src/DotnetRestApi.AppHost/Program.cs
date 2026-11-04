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

        builder.AddProject<Projects.DotnetRestApi>("api")
            .WithHttpEndpoint(port: 5000, name: "http")
            .WithReference(database, connectionName: "Postgres")
            .WaitFor(database)
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
            .WithEnvironment("Database__ApplyMigrations", "true");

        builder.Build().Run();
    }
}