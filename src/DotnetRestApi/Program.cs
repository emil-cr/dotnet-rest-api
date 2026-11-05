using Microsoft.AspNetCore.HttpLogging;
using org.company.api.Endpoints;
using org.company.business;
using Scalar.AspNetCore;

namespace org.company.api;

public static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Logging.AddSimpleConsole(options => options.IncludeScopes = true);
        builder.Services.AddHttpLogging(options =>
        {
            options.LoggingFields = HttpLoggingFields.RequestMethod
                | HttpLoggingFields.RequestPath
                | HttpLoggingFields.ResponseStatusCode
                | HttpLoggingFields.Duration;
            options.CombineLogs = true;
        });
        builder.Services.AddOpenApi();
        builder.Services.AddCatBreedServices(builder.Configuration, allowLocalHttp: builder.Environment.IsDevelopment());
        builder.Services.AddBusinessServices(
            builder.Configuration.GetConnectionString("Postgres")
                ?? throw new InvalidOperationException("ConnectionStrings:Postgres must be configured."));

        var app = builder.Build();

        if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:ApplyMigrations"))
        {
            await app.Services.InitializeDatabaseAsync(app.Lifetime.ApplicationStopping);
        }

        app.UseHttpLogging();

        app.MapOpenApi();
        app.MapScalarApiReference(options => options.WithTitle("Products and Categories API"));
        app.MapGet("/swagger", () => TypedResults.Redirect("/scalar/v1"))
            .ExcludeFromDescription();
        app.MapProducts();
        app.MapCategories();
        app.MapCatBreeds();

        await app.RunAsync();
    }
}