using System.ComponentModel;
using System.Reflection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.OpenApi;
using org.company.api.Endpoints;
using org.company.api.Endpoints.v1;
using org.company.api.Endpoints.v2;
using org.company.api.Middleware;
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
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = builder.Configuration["Authentication:Authority"];
                options.Audience = builder.Configuration["Authentication:Audience"];
                options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
            });
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddApiValidation();
        builder.Services.AddApiMetrics(builder.Configuration);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
        builder.Services.AddExceptionHandler<InvalidStorySprintExceptionHandler>();
        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT"
                };
                document.Security =
                [
                    new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
                    }
                ];
                return Task.CompletedTask;
            });

            options.CreateSchemaReferenceId = typeInfo =>
            {
                var defaultReferenceId =
                    Microsoft.AspNetCore.OpenApi.OpenApiOptions.CreateDefaultSchemaReferenceId(typeInfo);
                if (defaultReferenceId is null)
                {
                    return null;
                }

                var fullName = typeInfo.Type.FullName;
                if (fullName is null)
                {
                    return defaultReferenceId;
                }

                var genericArgumentsStart = fullName.IndexOf('[');
                if (genericArgumentsStart >= 0)
                {
                    fullName = fullName[..genericArgumentsStart];
                }

                fullName = fullName.Replace('+', '.');
                return new string(fullName
                    .Select(character => char.IsLetterOrDigit(character) || character is '.' or '_' or '-'
                        ? character
                        : '_')
                    .ToArray());
            };

            options.AddSchemaTransformer((schema, context, _) =>
            {
                var typeDescription = context.JsonTypeInfo.Type
                    .GetCustomAttribute<DescriptionAttribute>()?.Description;
                if (typeDescription is not null)
                {
                    schema.Description = typeDescription;
                }

                foreach (var property in context.JsonTypeInfo.Properties)
                {
                    var propertyDescription = property.AttributeProvider?
                        .GetCustomAttributes(typeof(DescriptionAttribute), inherit: true)
                        .OfType<DescriptionAttribute>()
                        .FirstOrDefault()?.Description;

                    if (propertyDescription is not null
                        && schema.Properties is not null
                        && schema.Properties.TryGetValue(property.Name, out var propertySchema))
                    {
                        propertySchema.Description = propertyDescription;
                    }
                }

                return Task.CompletedTask;
            });
        });
        builder.Services.AddBusinessServices(
            builder.Configuration.GetConnectionString("Postgres")
                ?? throw new InvalidOperationException("ConnectionStrings:Postgres must be configured."));
        builder.Services.AddSprintClosedPublishing(builder.Configuration);
        builder.Services.AddSprintActivatedPublishing(builder.Configuration);
        builder.Services.AddSprintClosedListening();
        builder.Services.AddSprintActivatedListening();

        var app = builder.Build();

        if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:ApplyMigrations"))
        {
            await app.Services.InitializeDatabaseAsync(app.Lifetime.ApplicationStopping);
        }

        app.UseHttpLogging();
        app.UseExceptionHandler();
        app.UseRouting();
        app.UseApiMetrics();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealth();
        app.MapApiMetrics();
        app.MapOpenApi().AllowAnonymous();
        app.MapScalarApiReference(options => options.WithTitle("Projects, Sprints and Stories API")).AllowAnonymous();
        app.MapGet("/swagger", () => TypedResults.Redirect("/scalar/v1"))
            .ExcludeFromDescription()
            .AllowAnonymous();

        var apiV1 = app.MapGroup("/api/v1")
            .WithMetadata(new ProducesResponseTypeMetadata(StatusCodes.Status401Unauthorized, typeof(void)));
        apiV1.MapProjects();
        apiV1.MapSprints();
        apiV1.MapStories();

        var apiV2 = app.MapGroup("/api/v2")
            .WithMetadata(new ProducesResponseTypeMetadata(StatusCodes.Status401Unauthorized, typeof(void)));
        apiV2.MapProjectsV2();

        await app.RunAsync();
    }
}