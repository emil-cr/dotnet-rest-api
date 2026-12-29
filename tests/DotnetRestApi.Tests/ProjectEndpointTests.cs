using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using org.company.api;
using org.company.api.Endpoints.v1;
using org.company.api.Endpoints.v2;
using org.company.api.Middleware;
using org.company.business;
using org.company.business.Messaging;
using org.company.business.Services;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class ProjectEndpointTests
{
    [Fact]
    public void RegistersResourceSpecificServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBusinessServices("Host=localhost;Database=unused;Username=unused");
        services.AddSingleton<ISprintStateChangedPublisher, TestSprintStateChangedPublisher>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
        using var scope = provider.CreateScope();

        Assert.IsType<ProjectService>(scope.ServiceProvider.GetRequiredService<IProjectService>());
        Assert.IsType<SprintService>(scope.ServiceProvider.GetRequiredService<ISprintService>());
        Assert.IsType<StoryService>(scope.ServiceProvider.GetRequiredService<IStoryService>());
    }

    [Theory]
    [InlineData("/api/v1/projects", "/api/v2/projects")]
    [InlineData("/api/v2/projects", "/api/v1/projects")]
    public async Task ManagesProjectsAcrossVersions(string path, string otherPath)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        var beforeCreate = DateTime.UtcNow;
        var createPayload = Payload(path, "Alpha", "First project");
        createPayload["id"] = "999";
        createPayload["key"] = "ALPHA";
        using var created = await client.PostAsJsonAsync(path, createPayload);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.EndsWith($"{path}/ALPHA", created.Headers.Location?.ToString());
        var createdProject = await created.Content.ReadFromJsonAsync<JsonElement>();
        var createdTimestamp = AssertProject(createdProject, path, "Alpha", "First project");
        var key = createdProject.GetProperty("key").GetString();
        Assert.Matches("^[A-Z]{5}$", key!);
        Assert.Equal("ALPHA", key);

        var list = await client.GetFromJsonAsync<JsonElement>(otherPath);
        Assert.Equal(1, list.GetArrayLength());
        var listTimestamp = AssertProject(list[0], otherPath, "Alpha", "First project");
        Assert.Equal(key, list[0].GetProperty("key").GetString());
        var fetched = await client.GetFromJsonAsync<JsonElement>($"{otherPath}/ALPHA");
        var fetchedTimestamp = AssertProject(fetched, otherPath, "Alpha", "First project");
        Assert.Equal(key, fetched.GetProperty("key").GetString());
        var createdAt = createdTimestamp ?? listTimestamp;
        Assert.NotNull(createdAt);
        Assert.InRange(createdAt.Value, beforeCreate, DateTime.UtcNow);
        Assert.Equal(listTimestamp, fetchedTimestamp);

        var updatePayload = Payload(otherPath, "alpha", "Updated");
        updatePayload["createdAt"] = DateTime.UtcNow.AddYears(1).ToString("O");
        updatePayload["key"] = "ZZZZZ";
        using var updated = await client.PutAsJsonAsync($"{otherPath}/ALPHA", updatePayload);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedProject = await updated.Content.ReadFromJsonAsync<JsonElement>();
        var updatedTimestamp = AssertProject(updatedProject, otherPath, "alpha", "Updated");
        Assert.Equal(key, updatedProject.GetProperty("key").GetString());
        if (updatedTimestamp.HasValue)
        {
            Assert.Equal(createdAt, updatedTimestamp);
        }
        var v2Project = await client.GetFromJsonAsync<JsonElement>("/api/v2/projects/ALPHA");
        Assert.Equal(createdAt, AssertProject(v2Project, "/api/v2/projects", "alpha", "Updated"));

        var updateWithoutKey = Payload(otherPath, "alpha", "Updated");
        updateWithoutKey.Remove("key");
        using var updatedWithoutKey = await client.PutAsJsonAsync($"{otherPath}/ALPHA", updateWithoutKey);
        Assert.Equal(HttpStatusCode.OK, updatedWithoutKey.StatusCode);
        Assert.Equal(key, (await updatedWithoutKey.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("key").GetString());

        var secondPayload = Payload(path, "Beta", "Second project");
        secondPayload["key"] = "BRAVO";
        using var second = await client.PostAsJsonAsync(path, secondPayload);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondProject = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("BRAVO", secondProject.GetProperty("key").GetString());
        var store = Assert.IsType<ProjectStore>(app.Services.GetRequiredService<IProjectRepository>());
        var addCalls = store.AddCalls;
        var duplicateKeyPayload = Payload(otherPath, "Gamma", "Duplicate key");
        duplicateKeyPayload["key"] = "ALPHA";
        using var duplicateKey = await client.PostAsJsonAsync(otherPath, duplicateKeyPayload);
        Assert.Equal(HttpStatusCode.Conflict, duplicateKey.StatusCode);
        Assert.Contains("A project with the same key already exists.", await duplicateKey.Content.ReadAsStringAsync());
        using var duplicate = await client.PostAsJsonAsync(path, Payload(path, "ALPHA", "Duplicate"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("A project with the same name already exists.", await duplicate.Content.ReadAsStringAsync());
        Assert.Equal(addCalls, store.AddCalls);
        var updateCalls = store.UpdateCalls;
        using var duplicateUpdate = await client.PutAsJsonAsync($"{otherPath}/BRAVO", Payload(otherPath, "ALPHA", "Duplicate"));
        Assert.Equal(HttpStatusCode.Conflict, duplicateUpdate.StatusCode);
        Assert.Equal(updateCalls, store.UpdateCalls);
        var unchangedProject = await client.GetFromJsonAsync<JsonElement>($"{otherPath}/BRAVO");
        Assert.Equal("Beta", unchangedProject.GetProperty(otherPath.Contains("/v1/") ? "displayName" : "name").GetString());
        Assert.Equal("Second project", unchangedProject.GetProperty("description").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{path}/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{path}/alpha")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{path}/ALPHA")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{otherPath}/ALPHA")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"{path}/ALPHA", Payload(path, "X", "X"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{otherPath}/ALPHA")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{otherPath}/BRAVO")).StatusCode);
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
        client.Authenticate();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Payload(path, " ", "A"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Payload(path, new string('x', 201), "A"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Payload(path, "A", ""))).StatusCode);
        var missingDescription = Payload(path, "A", "A");
        missingDescription.Remove("description");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, missingDescription)).StatusCode);
        var missingKey = Payload(path, "A", "A");
        missingKey.Remove("key");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, missingKey)).StatusCode);
        foreach (var invalidKey in new[] { "", "abcde", "ABCD", "ABCDEF", "ABCD1", "ABCD\n" })
        {
            var invalidPayload = Payload(path, "A", "A");
            invalidPayload["key"] = invalidKey;
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, invalidPayload)).StatusCode);
        }
        var wrongVersionPath = path.Contains("/v1/") ? "/api/v2/projects" : "/api/v1/projects";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, Payload(wrongVersionPath, "A", "A"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{path}/ABCDE", Payload(path, "", "A"))).StatusCode);
    }

    [Fact]
    public async Task ProjectMetricsTrackOutcomesDurationsAndSuccessfulChanges()
    {
        var metricsCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseMetrics = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var app = CreateApplication(metricsCompleted, releaseMetrics.Task, expectedMetricResponses: 11);
        await app.StartAsync();
        using var client = app.GetTestClient();

        try
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects")).StatusCode);
            client.Authenticate();
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/NOPEE")).StatusCode);
            Assert.Equal(HttpStatusCode.InternalServerError, (await client.GetAsync("/api/v1/projects/ERROR")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects", Payload("/api/v1/projects", "", "Details"))).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects", Payload("/api/v1/projects", "Private name", "Details"))).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/v1/projects", Payload("/api/v1/projects", "Private name", "Details"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v2/projects/ABCDE", Payload("/api/v2/projects", "Updated", "Details"))).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v2/projects/ABCDE")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v2/projects/ABCDE")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v2/projects")).StatusCode);
            Assert.False(metricsCompleted.Task.IsCompleted);
        }
        finally
        {
            releaseMetrics.TrySetResult();
        }

        await metricsCompleted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var metrics = await client.GetStringAsync("/metrics");
        var lines = metrics.Split('\n');
        AssertMetric(lines, "projects_api_requests_total", "v1", "list", "1", "http_response_status_code=\"401\"");
        AssertMetric(lines, "projects_api_requests_total", "v1", "list", "1", "http_response_status_code=\"200\"");
        AssertMetric(lines, "projects_api_requests_total", "v1", "get", "1", "http_response_status_code=\"404\"");
        AssertMetric(lines, "projects_api_requests_total", "v1", "get", "1", "http_response_status_code=\"500\"");
        AssertMetric(lines, "projects_api_requests_total", "v1", "create", "1", "http_response_status_code=\"400\"");
        AssertMetric(lines, "projects_api_requests_total", "v1", "create", "1", "http_response_status_code=\"201\"");
        AssertMetric(lines, "projects_api_requests_total", "v1", "create", "1", "http_response_status_code=\"409\"");
        AssertMetric(lines, "projects_api_requests_total", "v2", "delete", "1", "http_response_status_code=\"404\"");
        AssertMetric(lines, "projects_api_requests_total", "v2", "list", "1", "http_response_status_code=\"200\"");
        AssertMetric(lines, "projects_api_request_duration_seconds_count", "v1", "create", "3");
        AssertMetric(lines, "projects_api_request_duration_seconds_count", "v2", "delete", "2");
        Assert.Contains(lines, line => line.StartsWith("projects_api_request_duration_seconds_bucket{", StringComparison.Ordinal)
            && line.Contains("api_version=\"v1\"", StringComparison.Ordinal)
            && line.Contains("project_operation=\"create\"", StringComparison.Ordinal)
            && line.Contains("le=\"0.1\"", StringComparison.Ordinal));
        AssertMetric(lines, "projects_api_changes_total", "v1", "create", "1");
        AssertMetric(lines, "projects_api_changes_total", "v2", "update", "1");
        AssertMetric(lines, "projects_api_changes_total", "v2", "delete", "1");
        Assert.DoesNotContain("Private name", metrics);
        Assert.DoesNotContain(lines, line => line.StartsWith("projects_api_", StringComparison.Ordinal)
            && line.Contains("project_id=", StringComparison.Ordinal));
    }

    private static void AssertMetric(string[] lines, string name, string version, string operation, string value, string? additionalLabel = null)
    {
        var line = Assert.Single(lines, item =>
            item.StartsWith(name + "{", StringComparison.Ordinal)
            && item.Contains($"api_version=\"{version}\"", StringComparison.Ordinal)
            && item.Contains($"project_operation=\"{operation}\"", StringComparison.Ordinal)
            && (additionalLabel is null || item.Contains(additionalLabel, StringComparison.Ordinal)));
        Assert.EndsWith("} " + value, line.TrimEnd('\r'));
    }

    private static Dictionary<string, string> Payload(string path, string name, string description) =>
        new() { [path.Contains("/v1/") ? "displayName" : "name"] = name, ["description"] = description, ["key"] = "ABCDE" };

    private static DateTime? AssertProject(JsonElement project, string path, string name, string description)
    {
        var isV1 = path.Contains("/v1/");
        var expectedProperties = isV1
            ? new[] { "description", "displayName", "id", "key" }
            : new[] { "createdAt", "description", "id", "key", "name" };
        Assert.Equal(expectedProperties, project.EnumerateObject().Select(property => property.Name).OrderBy(property => property, StringComparer.Ordinal));
        Assert.Equal(1, project.GetProperty("id").GetInt32());
        Assert.Equal(name, project.GetProperty(isV1 ? "displayName" : "name").GetString());
        Assert.Equal(description, project.GetProperty("description").GetString());
        if (isV1)
        {
            return null;
        }

        var createdAt = project.GetProperty("createdAt").GetDateTime();
        Assert.Equal(DateTimeKind.Utc, createdAt.Kind);
        return createdAt;
    }

    private static WebApplication CreateApplication(
        TaskCompletionSource? metricsCompleted = null, Task? metricCompletionGate = null, int expectedMetricResponses = 0)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Services.AddApiValidation();
        builder.Services.AddApiMetrics(builder.Configuration);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
        builder.Services.AddTestAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddSingleton<IProjectRepository, ProjectStore>();
        builder.Services.AddScoped<IProjectService, ProjectService>();

        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseRouting();
        if (metricsCompleted is not null)
        {
            var completed = 0;
            app.Use(async (context, next) =>
            {
                if (context.GetEndpoint()?.Metadata.GetMetadata<ProjectEndpointMetadata>() is not null)
                {
                    // OnCompleted callbacks run in reverse registration order.
                    context.Response.OnCompleted(() =>
                    {
                        if (Interlocked.Increment(ref completed) == expectedMetricResponses)
                            metricsCompleted.TrySetResult();
                        return Task.CompletedTask;
                    });
                }
                await next(context);
            });
        }
        app.UseApiMetrics();
        if (metricCompletionGate is not null)
        {
            app.Use(async (context, next) =>
            {
                if (context.GetEndpoint()?.Metadata.GetMetadata<ProjectEndpointMetadata>() is not null)
                    context.Response.OnCompleted(() => metricCompletionGate);
                await next(context);
            });
        }
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapApiMetrics();
        app.MapGroup("/api/v1").MapProjects();
        app.MapGroup("/api/v2").MapProjectsV2();
        return app;
    }

    private sealed class ProjectStore : IProjectRepository
    {
        private readonly Dictionary<int, ProjectEntity> projects = [];
        private int nextId = 1;
        public int AddCalls { get; private set; }
        public int UpdateCalls { get; private set; }

        public Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ProjectEntity>>(projects.Values.ToArray());

        public Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken)
        {
            if (key == "ERROR")
                throw new InvalidOperationException("Simulated repository failure");
            var project = projects.Values.SingleOrDefault(project => project.Key == key);
            return Task.FromResult<ProjectEntity?>(project is null ? null : new ProjectEntity
            {
                Id = project.Id,
                Key = project.Key,
                Name = project.Name,
                Description = project.Description,
                CreatedAt = project.CreatedAt
            });
        }

        public Task<ProjectEntity> AddProjectAsync(ProjectEntity project, CancellationToken cancellationToken)
        {
            AddCalls++;
            EnsureUnique(project.Name, null);
            if (projects.Values.Any(existing => existing.Key == project.Key))
            {
                throw new DuplicateProjectKeyException(new InvalidOperationException("database detail"));
            }
            project.Id = nextId++;
            project.CreatedAt = DateTime.UtcNow;
            projects.Add(project.Id, project);
            return Task.FromResult(project);
        }

        public Task<ProjectEntity> UpdateProjectAsync(ProjectEntity project, CancellationToken cancellationToken)
        {
            UpdateCalls++;
            EnsureUnique(project.Name, project.Id);
            projects[project.Id] = project;
            return Task.FromResult(project);
        }

        public Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken)
        {
            var project = projects.Values.SingleOrDefault(item => item.Key == key);
            return Task.FromResult(project is not null && projects.Remove(project.Id));
        }

        public Task<bool> ProjectNameExistsAsync(string name, int? excludedProjectId, CancellationToken cancellationToken) =>
            Task.FromResult(projects.Values.Any(project => project.Id != excludedProjectId
                && string.Equals(project.Name, name, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ProjectKeyExistsAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult(projects.Values.Any(project => project.Key == key));

        public Task<bool> ProjectHasSprintsAsync(int projectId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task<bool> ProjectHasStoriesAsync(int projectId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        private void EnsureUnique(string name, int? id)
        {
            if (projects.Values.Any(project => project.Id != id && string.Equals(project.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DuplicateProjectNameException(new InvalidOperationException("database detail"));
            }
        }
    }
}
