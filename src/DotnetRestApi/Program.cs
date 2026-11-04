using org.company.api.Endpoints;
using Scalar.AspNetCore;

namespace org.company.api;

public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddOpenApi();

        var app = builder.Build();

        app.MapOpenApi();
        app.MapScalarApiReference(options => options.WithTitle("Products and Categories API"));
        app.MapGet("/swagger", () => TypedResults.Redirect("/scalar/v1"))
            .ExcludeFromDescription();
        app.MapProducts();
        app.MapCategories();

        app.Run();
    }
}