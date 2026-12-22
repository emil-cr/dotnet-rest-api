using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using org.company.api;
using org.company.api.Endpoints.v1;
using org.company.api.Endpoints.v2;
using org.company.api.Middleware;
using org.company.business.Services;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Readers;
using org.company.data.Writers;
using Xunit;

namespace org.company.external.Tests;

public sealed class ProjectEndpointTests
{
    [Theory]
    [InlineData("/api/v1/projects", "/api/v2/projects")]
    [InlineData("/api/v2/projects", "/api/v1/projects")]
    public async Task ManagesProjectsAcrossVersions(string path, string otherPath)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.AuthenticateProductWriter();

        var beforeCreate = DateTime.UtcNow;
        using var created = await client.PostAsJsonAsync(path, Payload(path, "Alpha", "First project"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.EndsWith($"{path}/1", created.Headers.Location?.ToString());
        var createdTimestamp = AssertProject(await created.Content.ReadFromJsonAsync<JsonElement>(), path, "Alpha", "First project");

        var list = await client.GetFromJsonAsync<JsonElement>(otherPath);
        Assert.Equal(1, list.GetArrayLength());
        var listTimestamp = AssertProject(list[0], otherPath, "Alpha", "First project");
        var fetched = await client.GetFromJsonAsync<JsonElement>($"{otherPath}/1");
        var fetchedTimestamp = AssertProject(fetched, otherPath, "Alpha", "First project");
        var createdAt = createdTimestamp ?? listTimestamp;
        Assert.NotNull(createdAt);
        Assert.InRange(createdAt.Value, beforeCreate, DateTime.UtcNow);
        Assert.Equal(listTimestamp, fetchedTimestamp);

        var updatePayload = Payload(otherPath, "alpha", "Updated");
        updatePayload["created_at"] = DateTime.UtcNow.AddYears(1).ToString("O");
        using var updated = await client.PutAsJsonAsync($"{otherPath}/1", updatePayload);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedTimestamp = AssertProject(await updated.Content.ReadFromJsonAsync<JsonElement>(), otherPath, "alpha", "Updated");
        if (updatedTimestamp.HasValue)
        {
            Assert.Equal(createdAt, updatedTimestamp);
        }
        var v2Project = await client.GetFromJsonAsync<JsonElement>("/api/v2/projects/1");
        Assert.Equal(createdAt, AssertProject(v2Project, "/api/v2/projects", "alpha", "Updated"));

        using var second = await client.PostAsJsonAsync(path, Payload(path, "Beta", "Second project"));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        using var duplicate = await client.PostAsJsonAsync(path, Payload(path, "ALPHA", "Duplicate"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("A project with the same name already exists.", await duplicate.Content.ReadAsStringAsync());
        using var duplicateUpdate = await client.PutAsJsonAsync($"{otherPath}/2", Payload(otherPath, "ALPHA", "Duplicate"));
        Assert.Equal(HttpStatusCode.Conflict, duplicateUpdate.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{path}/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{otherPath}/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"{path}/1", Payload(path, "X", "X"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{otherPath}/1")).StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/projects")]
    [InlineData("/api/v2/projects")]
    public async Task RequiresAuthenticationAndValidProjectFields(string path)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        client.AuthenticateProductWriter();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Payload(path, " ", "A"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Payload(path, new string('x', 201), "A"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Payload(path, "A", ""))).StatusCode);
        var missingDescription = Payload(path, "A", "A");
        missingDescription.Remove("description");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, missingDescription)).StatusCode);
        var wrongVersionPath = path.Contains("/v1/") ? "/api/v2/projects" : "/api/v1/projects";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Payload(wrongVersionPath, "A", "A"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{path}/1", Payload(path, "", "A"))).StatusCode);
    }

    private static Dictionary<string, string> Payload(string path, string name, string description) =>
        new() { [path.Contains("/v1/") ? "displayName" : "name"] = name, ["description"] = description };

    private static DateTime? AssertProject(JsonElement project, string path, string name, string description)
    {
        var isV1 = path.Contains("/v1/");
        var expectedProperties = isV1
            ? new[] { "description", "displayName", "id" }
            : new[] { "created_at", "description", "id", "name" };
        Assert.Equal(expectedProperties, project.EnumerateObject().Select(property => property.Name).OrderBy(property => property, StringComparer.Ordinal));
        Assert.Equal(1, project.GetProperty("id").GetInt32());
        Assert.Equal(name, project.GetProperty(isV1 ? "displayName" : "name").GetString());
        Assert.Equal(description, project.GetProperty("description").GetString());
        if (isV1)
        {
            return null;
        }

        var createdAt = project.GetProperty("created_at").GetDateTime();
        Assert.Equal(DateTimeKind.Utc, createdAt.Kind);
        return createdAt;
    }

    private static WebApplication CreateApplication()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Services.AddApiValidation();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
        builder.Services.AddProductTestAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddSingleton<ProjectStore>();
        builder.Services.AddSingleton<ICatalogReader>(services => services.GetRequiredService<ProjectStore>());
        builder.Services.AddSingleton<ICatalogWriter>(services => services.GetRequiredService<ProjectStore>());
        builder.Services.AddScoped<IProjectService, ProjectService>();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGroup("/api/v1").MapProjects();
        app.MapGroup("/api/v2").MapProjectsV2();
        return app;
    }

    private sealed class ProjectStore : ICatalogReader, ICatalogWriter
    {
        private readonly Dictionary<int, ProjectEntity> projects = [];
        private int nextId = 1;

        public Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ProjectEntity>>(projects.Values.ToArray());

        public Task<ProjectEntity?> GetProjectByIdAsync(int id, CancellationToken cancellationToken) =>
            Task.FromResult(projects.GetValueOrDefault(id));

        public Task<ProjectEntity> AddProjectAsync(string name, string description, CancellationToken cancellationToken)
        {
            EnsureUnique(name, null);
            var project = new ProjectEntity { Id = nextId++, Name = name, Description = description, CreatedAt = DateTime.UtcNow };
            projects.Add(project.Id, project);
            return Task.FromResult(project);
        }

        public Task<ProjectEntity?> UpdateProjectAsync(int id, string name, string description, CancellationToken cancellationToken)
        {
            if (!projects.TryGetValue(id, out var project))
            {
                return Task.FromResult<ProjectEntity?>(null);
            }

            EnsureUnique(name, id);
            project.Name = name;
            project.Description = description;
            return Task.FromResult<ProjectEntity?>(project);
        }

        public Task<bool> DeleteProjectAsync(int id, CancellationToken cancellationToken) =>
            Task.FromResult(projects.Remove(id));

        private void EnsureUnique(string name, int? id)
        {
            if (projects.Values.Any(project => project.Id != id && string.Equals(project.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DuplicateProjectNameException(new InvalidOperationException("database detail"));
            }
        }

        public Task<IReadOnlyList<ProductEntity>> GetProductsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProductEntity?> GetProductByIdAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CategoryEntity>> GetCategoriesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CategoryEntity?> GetCategoryByIdAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProductEntity> AddProductAsync(string name, decimal price, string email, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProductEntity?> UpdateProductAsync(int id, string name, decimal price, string email, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> DeleteProductAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CategoryEntity> AddCategoryAsync(string name, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CategoryEntity?> UpdateCategoryAsync(int id, string name, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> DeleteCategoryAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
