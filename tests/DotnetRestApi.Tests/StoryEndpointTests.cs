using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using org.company.api;
using org.company.api.Endpoints.v1;
using org.company.api.Endpoints.v1.Models;
using org.company.api.Middleware;
using org.company.business.Services;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class StoryEndpointTests
{
    [Fact]
    public async Task ManagesStoriesWithOptionalFieldsAndDefaultStatus()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/stories")).StatusCode);
        client.Authenticate();
        Assert.Empty((await client.GetFromJsonAsync<Story[]>("/api/v1/stories"))!);

        using var created = await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", projectId = 1 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.EndsWith("/api/v1/stories/1", created.Headers.Location?.ToString());
        var story = new Story(1, "Story", "", "New", 1, null, null);
        Assert.Equal(story, await created.Content.ReadFromJsonAsync<Story>());
        Assert.Equal(story, await client.GetFromJsonAsync<Story>("/api/v1/stories/1"));
        Assert.Equal(story, Assert.Single((await client.GetFromJsonAsync<Story[]>("/api/v1/stories"))!));

        using var updated = await client.PutAsJsonAsync("/api/v1/stories/1",
            new { name = "Updated", description = "Details", status = "Development", projectId = 1, sprintId = 10, storyPoints = 1 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(new Story(1, "Updated", "Details", "Development", 1, 10, 1), await updated.Content.ReadFromJsonAsync<Story>());
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/stories/1", new { name = "Story", description = "", projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v2/stories")).StatusCode);
    }

    [Theory]
    [InlineData("New")]
    [InlineData("In preparation")]
    [InlineData("Development")]
    [InlineData("Test")]
    [InlineData("Completed")]
    [InlineData("Closed")]
    public async Task AcceptsEachStoryStatus(string status)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        using var response = await client.PostAsJsonAsync("/api/v1/stories",
            new { name = "Story", description = "Details", status, projectId = 1 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(status, (await response.Content.ReadFromJsonAsync<Story>())!.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(13)]
    [InlineData(20)]
    public async Task AcceptsAllowedStoryPoints(int? points)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        using var created = await client.PostAsJsonAsync("/api/v1/stories",
            new { name = "Story", description = "", projectId = 1, storyPoints = points });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(points, (await created.Content.ReadFromJsonAsync<Story>())!.StoryPoints);
        using var updated = await client.PutAsJsonAsync("/api/v1/stories/1",
            new { name = "Story", description = "", projectId = 1, storyPoints = points });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(points, (await updated.Content.ReadFromJsonAsync<Story>())!.StoryPoints);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(21)]
    public async Task RejectsOtherStoryPointsOnCreateAndUpdate(int points)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/stories",
            new { name = "Story", description = "", projectId = 1 })).StatusCode);
        var payload = new { name = "Story", description = "", projectId = 1, storyPoints = points };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", payload)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/stories/1", payload)).StatusCode);
        Assert.Null((await client.GetFromJsonAsync<Story>("/api/v1/stories/1"))!.StoryPoints);
    }

    [Fact]
    public async Task RejectsInvalidValuesAndRelationships()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = " ", description = "", projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = new string('a', 201), description = "", projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = (string?)null, projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", status = "new", projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", status = (string?)null, projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", projectId = 1, storyPoints = -1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", projectId = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", projectId = 1, sprintId = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", projectId = 999 })).StatusCode);
        using var mismatch = await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", projectId = 2, sprintId = 10 });
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        var problem = await mismatch.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.Contains("sprintId", problem!.Errors.Keys);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", projectId = 1, sprintId = 999 })).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/stories", new { name = "Story", description = "", projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/stories/1", new { name = "Story", description = "", projectId = 2, sprintId = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/stories/1", new { name = "Story", description = "", projectId = 999 })).StatusCode);
    }

    [Fact]
    public async Task StoryMetricsTrackRequestsDurationsAndSuccessfulChanges()
    {
        await using var app = CreateApplication(includeMetrics: true);
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/stories")).StatusCode);
        client.Authenticate();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/stories")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/stories",
            new { name = "Story", description = "", projectId = 1, storyPoints = 4 })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/stories",
            new { name = "Private story", description = "", projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/stories/1",
            new { name = "Updated", description = "", projectId = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/stories/1")).StatusCode);

        var metrics = await client.GetStringAsync("/metrics");
        var lines = metrics.Split('\n');
        MetricAssertions.HasValue(lines, "stories_api_requests_total", "1",
            "api_version=\"v1\"", "story_operation=\"list\"", "http_response_status_code=\"401\"");
        MetricAssertions.HasValue(lines, "stories_api_requests_total", "1",
            "story_operation=\"create\"", "http_response_status_code=\"400\"");
        MetricAssertions.HasValue(lines, "stories_api_requests_total", "1",
            "story_operation=\"delete\"", "http_response_status_code=\"404\"");
        MetricAssertions.HasValue(lines, "stories_api_requests_total", "1",
            "story_operation=\"get\"", "http_response_status_code=\"200\"");
        MetricAssertions.HasValue(lines, "stories_api_request_duration_seconds_count", "2", "story_operation=\"create\"");
        MetricAssertions.HasValue(lines, "stories_api_changes_total", "1", "story_operation=\"create\"");
        MetricAssertions.HasValue(lines, "stories_api_changes_total", "1", "story_operation=\"update\"");
        MetricAssertions.HasValue(lines, "stories_api_changes_total", "1", "story_operation=\"delete\"");
        Assert.Contains(lines, line => line.StartsWith("stories_api_request_duration_seconds_bucket{", StringComparison.Ordinal)
            && line.Contains("story_operation=\"create\"", StringComparison.Ordinal)
            && line.Contains("le=\"0.1\"", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.StartsWith("stories_api_", StringComparison.Ordinal)
            && line.Contains("project_id=", StringComparison.Ordinal));
        Assert.DoesNotContain("Private story", metrics);
    }

    private static WebApplication CreateApplication(bool includeMetrics = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Services.AddApiValidation();
        if (includeMetrics)
        {
            builder.Services.AddApiMetrics();
        }
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddExceptionHandler<InvalidStorySprintExceptionHandler>();
        builder.Services.AddTestAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddSingleton<IStoryRepository, StoryStore>();
        builder.Services.AddScoped<IStoryService, StoryService>();
        var app = builder.Build();
        app.UseExceptionHandler();
        if (includeMetrics)
        {
            app.UseRouting();
            app.UseApiMetrics();
        }
        app.UseAuthentication();
        app.UseAuthorization();
        if (includeMetrics)
        {
            app.MapApiMetrics();
        }
        app.MapGroup("/api/v1").MapStories();
        return app;
    }

    private sealed class StoryStore : IStoryRepository
    {
        private readonly Dictionary<int, StoryEntity> stories = [];
        private int nextId = 1;

        public Task<IReadOnlyList<StoryEntity>> GetStoriesAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StoryEntity>>(stories.Values.OrderBy(story => story.Id).ToArray());

        public Task<StoryEntity?> GetStoryByIdAsync(int id, CancellationToken cancellationToken) =>
            Task.FromResult(stories.GetValueOrDefault(id));

        public Task<StoryEntity> AddStoryAsync(StoryEntity story, CancellationToken cancellationToken)
        {
            Validate(story);
            story.Id = nextId++;
            stories.Add(story.Id, story);
            return Task.FromResult(story);
        }

        public Task<StoryEntity?> UpdateStoryAsync(int id, StoryEntity story, CancellationToken cancellationToken)
        {
            if (!stories.ContainsKey(id))
            {
                return Task.FromResult<StoryEntity?>(null);
            }
            Validate(story);
            story.Id = id;
            stories[id] = story;
            return Task.FromResult<StoryEntity?>(story);
        }

        public Task<bool> DeleteStoryAsync(int id, CancellationToken cancellationToken) => Task.FromResult(stories.Remove(id));

        private static void Validate(StoryEntity story)
        {
            if (story.ProjectId is not (1 or 2))
            {
                throw new StoryProjectNotFoundException(story.ProjectId, new InvalidOperationException("database detail"));
            }
            if (story.SprintId is not null && (story.SprintId != 10 || story.ProjectId != 1))
            {
                throw new StorySprintNotInProjectException(new InvalidOperationException("database detail"));
            }
        }
    }
}
