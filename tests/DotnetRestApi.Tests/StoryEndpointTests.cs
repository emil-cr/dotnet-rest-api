using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using org.company.api;
using org.company.api.Endpoints.v1;
using org.company.api.Endpoints.v1.Models;
using org.company.api.Middleware;
using org.company.business.Exceptions;
using org.company.business.Messaging;
using org.company.business.Services;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class StoryEndpointTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BulkSprintStoryUpdatesAreScopedAndPreserveOtherFields(bool close)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        var repository = app.Services.GetRequiredService<IStoryRepository>();
        var stories = new List<StoryEntity>();
        foreach (var status in Enum.GetValues<StoryStatus>())
        {
            stories.Add(await repository.AddStoryAsync(new StoryEntity
            {
                Name = $"Story {status}", Description = "Preserve details", ProjectId = 1,
                SprintId = 10, Status = status, StoryPoints = 8
            }, CancellationToken.None));
        }
        foreach (var (projectId, sprintId) in new (int, int?)[] { (1, 12), (1, null), (2, 20) })
        {
            var story = await repository.AddStoryAsync(new StoryEntity
            {
                Name = "Other story", Description = "Preserve details",
                ProjectId = projectId, Status = StoryStatus.Test, StoryPoints = 3
            }, CancellationToken.None);
            story.SprintId = sprintId;
            stories.Add(story);
        }
        var before = stories.Select(story => (
            story.Id, story.Name, story.Description, story.ProjectId, story.SprintId, story.Status, story.StoryPoints)).ToArray();
        await using var scope = app.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IStoryService>();
        var target = close ? StoryStatus.Closed : StoryStatus.Ready;
        var changed = close
            ? await service.CloseSprintStoriesAsync(1, 10, CancellationToken.None)
            : await service.MakeReadySprintStoriesAsync(1, 10, CancellationToken.None);
        Assert.Equal(before.Count(story => story.ProjectId == 1 && story.SprintId == 10 && story.Status != target), changed);
        Assert.Equal(0, close
            ? await service.CloseSprintStoriesAsync(2, 10, CancellationToken.None)
            : await service.MakeReadySprintStoriesAsync(2, 10, CancellationToken.None));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (close)
                await service.CloseSprintStoriesAsync("ALPHA", 10, CancellationToken.None);
            else
                await service.MakeReadySprintStoriesAsync("ALPHA", 10, CancellationToken.None);

            foreach (var expected in before)
            {
                var actual = await repository.GetStoryByIdAsync(expected.ProjectId, expected.Id, CancellationToken.None);
                Assert.NotNull(actual);
                Assert.Equal(expected.ProjectId == 1 && expected.SprintId == 10 ? target : expected.Status, actual.Status);
                Assert.Equal((expected.Id, expected.Name, expected.Description, expected.ProjectId, expected.SprintId, expected.StoryPoints),
                    (actual.Id, actual.Name, actual.Description, actual.ProjectId, actual.SprintId, actual.StoryPoints));
            }
            Assert.Equal(0, close
                ? await service.CloseSprintStoriesAsync(1, 10, CancellationToken.None)
                : await service.MakeReadySprintStoriesAsync(1, 10, CancellationToken.None));
        }
    }

    [Theory]
    [InlineData(true, "NOPEE", 10, "Project")]
    [InlineData(false, "NOPEE", 10, "Project")]
    [InlineData(true, "ALPHA", 99, "Sprint")]
    [InlineData(false, "ALPHA", 99, "Sprint")]
    [InlineData(true, "BRAVO", 10, "Sprint")]
    [InlineData(false, "BRAVO", 10, "Sprint")]
    public async Task BulkSprintStoryUpdatesRejectMissingOrWrongProjectSprints(bool close, string projectKey, int sprintId, string resource)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        var repository = app.Services.GetRequiredService<IStoryRepository>();
        var story = await repository.AddStoryAsync(new StoryEntity
        {
            Name = "Story", Description = "", ProjectId = 1, SprintId = 10, Status = StoryStatus.Development
        }, CancellationToken.None);
        await using var scope = app.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IStoryService>();

        var exception = await Assert.ThrowsAsync<NotFoundException>(() => close
            ? service.CloseSprintStoriesAsync(projectKey, sprintId, CancellationToken.None)
            : service.MakeReadySprintStoriesAsync(projectKey, sprintId, CancellationToken.None));

        Assert.Equal(resource, exception.Resource);
        Assert.Equal(StoryStatus.Development, (await repository.GetStoryByIdAsync(1, story.Id, CancellationToken.None))!.Status);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    public async Task ListsOnlyStoriesAssignedToTheRequestedSprintInIdOrder(int sprintId)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        var repository = app.Services.GetRequiredService<IStoryRepository>();
        var otherSprint = await repository.AddStoryAsync(new StoryEntity
        {
            Name = "Other sprint", Description = "", ProjectId = 1, Status = StoryStatus.New
        }, CancellationToken.None);
        otherSprint.SprintId = sprintId == 10 ? 12 : 10;
        var first = await repository.AddStoryAsync(new StoryEntity
        {
            Name = "ALPHA: First", Description = "Details", ProjectId = 1, Status = StoryStatus.Development, StoryPoints = 8
        }, CancellationToken.None);
        first.SprintId = sprintId;
        await repository.AddStoryAsync(new StoryEntity
        {
            Name = "Unassigned", Description = "", ProjectId = 1, Status = StoryStatus.New
        }, CancellationToken.None);
        var second = await repository.AddStoryAsync(new StoryEntity
        {
            Name = "ALPHA: Second", Description = "", ProjectId = 1, Status = StoryStatus.Completed
        }, CancellationToken.None);
        second.SprintId = sprintId;
        var otherProject = await repository.AddStoryAsync(new StoryEntity
        {
            Name = "Other project", Description = "", ProjectId = 2, Status = StoryStatus.New
        }, CancellationToken.None);
        otherProject.SprintId = 20;

        var stories = await client.GetFromJsonAsync<Story[]>($"/api/v1/projects/ALPHA/sprints/{sprintId}/stories");
        Assert.Equal(new[]
        {
            new Story(first.Id, first.Name, first.Description, "Development", 1, sprintId, 8),
            new Story(second.Id, second.Name, second.Description, "Completed", 1, sprintId, null)
        }, stories);
    }

    [Fact]
    public async Task SprintStoryListingRequiresAuthenticationAndAnExistingProjectScopedSprint()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects/ALPHA/sprints/10/stories")).StatusCode);
        client.Authenticate();
        Assert.Empty((await client.GetFromJsonAsync<Story[]>("/api/v1/projects/ALPHA/sprints/10/stories"))!);
        Assert.Empty((await client.GetFromJsonAsync<Story[]>("/api/v1/projects/BRAVO/sprints/20/stories"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/BRAVO/sprints/10/stories")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/ALPHA/sprints/20/stories")).StatusCode);
        using var missingSprint = await client.GetAsync("/api/v1/projects/ALPHA/sprints/99/stories");
        Assert.Equal(HttpStatusCode.NotFound, missingSprint.StatusCode);
        Assert.Contains("Sprint 99 was not found.", await missingSprint.Content.ReadAsStringAsync());
        using var missingProject = await client.GetAsync("/api/v1/projects/NOPEE/sprints/10/stories");
        Assert.Equal(HttpStatusCode.NotFound, missingProject.StatusCode);
        Assert.Contains("Project NOPEE was not found.", await missingProject.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SprintStoryListingRecordsStoryMetrics()
    {
        await using var app = CreateApplication(includeMetrics: true);
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects/ALPHA/sprints/10/stories")).StatusCode);
        client.Authenticate();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects/ALPHA/sprints/10/stories")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/ALPHA/sprints/99/stories")).StatusCode);

        var lines = (await client.GetStringAsync("/metrics")).Split('\n');
        MetricAssertions.HasValue(lines, "stories_api_requests_total", "1",
            "story_operation=\"list_by_sprint\"", "http_response_status_code=\"401\"");
        MetricAssertions.HasValue(lines, "stories_api_requests_total", "1",
            "story_operation=\"list_by_sprint\"", "http_response_status_code=\"200\"");
        MetricAssertions.HasValue(lines, "stories_api_requests_total", "1",
            "story_operation=\"list_by_sprint\"", "http_response_status_code=\"404\"");
        MetricAssertions.HasValue(lines, "stories_api_request_duration_seconds_count", "3",
            "story_operation=\"list_by_sprint\"");
    }

    [Fact]
    public async Task UsesHyphenatedProjectKeyForEveryStoryRoute()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        var routes = app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith(
                "/api/v1/projects/{project-key}/stories", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(7, routes.Length);
        foreach (var route in routes)
        {
            Assert.Contains(route.RoutePattern.Parameters, parameter => parameter.Name == "project-key");
            Assert.DoesNotContain(route.RoutePattern.Parameters, parameter => parameter.Name == "projectKey");
        }
    }

    [Fact]
    public async Task ManagesStoriesWithOptionalFieldsAndDefaultStatus()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects/ALPHA/stories")).StatusCode);
        client.Authenticate();
        Assert.Empty((await client.GetFromJsonAsync<Story[]>("/api/v1/projects/ALPHA/stories"))!);

        using var created = await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = "Story", description = "", projectId = 2, projectKey = "BRAVO" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.EndsWith("/api/v1/projects/ALPHA/stories/1", created.Headers.Location?.ToString());
        var story = new Story(1, "ALPHA: Story", "", "New", 1, null, null);
        Assert.Equal(story, await created.Content.ReadFromJsonAsync<Story>());
        Assert.Equal(story, await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"));
        Assert.Equal(story, Assert.Single((await client.GetFromJsonAsync<Story[]>("/api/v1/projects/ALPHA/stories"))!));

        using var updated = await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1",
            new { name = "ALPHA: Updated", description = "Details", status = "Development", sprintId = 10, storyPoints = 1, projectId = 2, projectKey = "BRAVO" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(new Story(1, "ALPHA: Updated", "Details", "New", 1, null, 1), await updated.Content.ReadFromJsonAsync<Story>());
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/projects/ALPHA/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/ALPHA/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/projects/ALPHA/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1", new { name = "Story", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v2/stories")).StatusCode);
    }

    [Theory]
    [InlineData(StoryStatus.Development, "Development")]
    [InlineData(StoryStatus.Closed, "Closed")]
    public async Task UpdatesOnlyEditableFieldsAndPreservesStatusAndSprint(StoryStatus status, string statusValue)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        var repository = app.Services.GetRequiredService<IStoryRepository>();
        await repository.AddStoryAsync(new StoryEntity
        {
            Name = "ALPHA: Story",
            Description = "Original",
            Status = status,
            ProjectId = 1,
            SprintId = 10,
            StoryPoints = 3
        }, CancellationToken.None);

        using var response = await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1",
            new { name = "Updated", description = "Details", storyPoints = 5, status = "New", sprintId = 999, projectId = 2 });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = new Story(1, "ALPHA: Updated", "Details", statusValue, 1, 10, 5);
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<Story>());
        Assert.Equal(expected, await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"));

        using var clearedPoints = await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1",
            new { name = "Updated", description = "Details" });
        Assert.Equal(HttpStatusCode.OK, clearedPoints.StatusCode);
        Assert.Equal(expected with { StoryPoints = null }, await clearedPoints.Content.ReadFromJsonAsync<Story>());
        Assert.Equal(expected with { StoryPoints = null }, await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"));
    }

    [Fact]
    public async Task AdvancesStoryThroughAllowedStatusesWithoutChangingOtherFields()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        await app.Services.GetRequiredService<IStoryRepository>().AddStoryAsync(new StoryEntity
        {
            Name = "ALPHA: Story",
            Description = "Details",
            Status = StoryStatus.New,
            ProjectId = 1,
            SprintId = 10,
            StoryPoints = 3
        }, CancellationToken.None);

        foreach (var status in new[] { "In preparation", "Ready", "Development", "Test", "Completed" })
        {
            using var response = await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/stories/1/status",
                new { status, name = "Changed", sprintId = 999, projectId = 2 });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var expected = new Story(1, "ALPHA: Story", "Details", status, 1, 10, 3);
            Assert.Equal(expected, await response.Content.ReadFromJsonAsync<Story>());
            Assert.Equal(expected, await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"));
        }
    }

    [Theory]
    [InlineData(StoryStatus.New, "New", "Development")]
    [InlineData(StoryStatus.InPreparation, "In preparation", "New")]
    [InlineData(StoryStatus.InPreparation, "In preparation", "Development")]
    [InlineData(StoryStatus.New, "New", "Ready")]
    [InlineData(StoryStatus.Ready, "Ready", "In preparation")]
    [InlineData(StoryStatus.Ready, "Ready", "Test")]
    [InlineData(StoryStatus.Ready, "Ready", "Ready")]
    [InlineData(StoryStatus.InPreparation, "In preparation", "ready")]
    [InlineData(StoryStatus.Development, "Development", "Development")]
    [InlineData(StoryStatus.Test, "Test", "Closed")]
    [InlineData(StoryStatus.Completed, "Completed", "Closed")]
    [InlineData(StoryStatus.Closed, "Closed", "New")]
    [InlineData(StoryStatus.New, "New", "in preparation")]
    [InlineData(StoryStatus.New, "New", "InPreparation")]
    [InlineData(StoryStatus.New, "New", "1")]
    public async Task RejectsInvalidStoryStatusTransitions(StoryStatus current, string currentValue, string requested)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        await app.Services.GetRequiredService<IStoryRepository>().AddStoryAsync(new StoryEntity
        {
            Name = "ALPHA: Story", Description = "", Status = current, ProjectId = 1
        }, CancellationToken.None);

        using var response = await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/stories/1/status", new { status = requested });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(currentValue, (await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"))!.Status);
    }

    [Fact]
    public async Task StatusChangeRequiresAuthenticationValidBodyAndMatchingProject()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        var path = "/api/v1/projects/ALPHA/stories/1/status";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PatchAsJsonAsync(path, new { status = "In preparation" })).StatusCode);
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories",
            new { name = "Story", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { status = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/BRAVO/stories/1/status", new { status = "In preparation" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/NOPEE/stories/1/status", new { status = "In preparation" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/stories/999/status", new { status = "In preparation" })).StatusCode);
        Assert.Equal("New", (await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"))!.Status);
    }

    [Fact]
    public async Task RejectsStatusChangeIfAnotherRequestChangedTheStatus()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        var store = (StoryStore)app.Services.GetRequiredService<IStoryRepository>();
        var story = await store.AddStoryAsync(new StoryEntity
        {
            Name = "ALPHA: Story", Description = "", Status = StoryStatus.New, ProjectId = 1
        }, CancellationToken.None);
        store.BeforeStatusUpdate = () => story.Status = StoryStatus.Development;

        using var response = await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/stories/1/status",
            new { status = "In preparation" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Development", (await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"))!.Status);
    }

    [Fact]
    public async Task AssignsAndUnassignsStoryWithoutChangingOtherFields()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        var store = (StoryStore)app.Services.GetRequiredService<IStoryRepository>();
        await store.AddStoryAsync(new StoryEntity
        {
            Name = "ALPHA: Story", Description = "Details", Status = StoryStatus.Development,
            ProjectId = 1, StoryPoints = 5
        }, CancellationToken.None);
        const string path = "/api/v1/projects/ALPHA/stories/1/sprint";

        using var assigned = await client.PatchAsJsonAsync(path, new { sprintId = 10 });
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        var expected = new Story(1, "ALPHA: Story", "Details", "Development", 1, 10, 5);
        Assert.Equal(expected, await assigned.Content.ReadFromJsonAsync<Story>());
        Assert.Equal(expected, await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"));
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync(path, new { sprintId = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { sprintId = 12 })).StatusCode);
        Assert.Equal(expected, await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"));

        using var unassigned = await client.PatchAsJsonAsync(path, new { sprintId = (int?)null });
        Assert.Equal(HttpStatusCode.OK, unassigned.StatusCode);
        Assert.Equal(expected with { SprintId = null }, await unassigned.Content.ReadFromJsonAsync<Story>());
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync(path, new { sprintId = (int?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync(path, new { sprintId = 12 })).StatusCode);
        Assert.Equal(12, (await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"))!.SprintId);
    }

    [Fact]
    public async Task SprintAssignmentValidatesAuthenticationBodyProjectAndSprintState()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        const string path = "/api/v1/projects/ALPHA/stories/1/sprint";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PatchAsJsonAsync(path, new { sprintId = 10 })).StatusCode);
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories",
            new { name = "Story", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { sprintId = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { sprintId = -1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { sprintId = 999 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { sprintId = 20 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { sprintId = 11 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/BRAVO/stories/1/sprint", new { sprintId = 20 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/NOPEE/stories/1/sprint", new { sprintId = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/stories/999/sprint", new { sprintId = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync(path, new { sprintId = 10 })).StatusCode);
        var store = (StoryStore)app.Services.GetRequiredService<IStoryRepository>();
        store.CloseSprint(10);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { sprintId = (int?)null })).StatusCode);
        Assert.Equal(10, (await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"))!.SprintId);
    }

    [Theory]
    [InlineData("Development", 10)]
    [InlineData("invalid", -1)]
    public async Task CreatesNewUnassignedStoriesEvenIfStatusOrSprintAreSupplied(string status, int sprintId)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        using var created = await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories",
            new { name = "Story", description = "", status, sprintId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var story = await created.Content.ReadFromJsonAsync<Story>();
        Assert.Equal("New", story!.Status);
        Assert.Null(story.SprintId);
        Assert.Equal(story, await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"));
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
        using var created = await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories",
            new { name = "Story", description = "", storyPoints = points });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(points, (await created.Content.ReadFromJsonAsync<Story>())!.StoryPoints);
        using var updated = await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1",
            new { name = "Story", description = "", storyPoints = points });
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
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories",
            new { name = "Story", description = "" })).StatusCode);
        var payload = new { name = "Story", description = "", storyPoints = points };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", payload)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1", payload)).StatusCode);
        Assert.Null((await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"))!.StoryPoints);
    }

    [Fact]
    public async Task RejectsInvalidValuesAndRelationships()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = " ", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = (string?)null, description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = new string('a', 201), description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = "Story", description = (string?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = "Story", description = "", storyPoints = -1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/v1/projects/NOPEE/stories", new { name = "Story", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = "Story", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1", new { description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1", new { name = "Story" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/projects/NOPEE/stories/1", new { name = "Story", description = "" })).StatusCode);
    }

    [Fact]
    public async Task ScopesEveryOperationToTheProject()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = "One", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/BRAVO/stories", new { name = "Two", description = "" })).StatusCode);
        var alphaStories = await client.GetFromJsonAsync<Story[]>("/api/v1/projects/ALPHA/stories");
        var bravoStories = await client.GetFromJsonAsync<Story[]>("/api/v1/projects/BRAVO/stories");
        Assert.Equal("ALPHA: One", Assert.Single(alphaStories!).Name);
        Assert.Equal("BRAVO: Two", Assert.Single(bravoStories!).Name);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/NOPEE/stories")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/BRAVO/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/projects/BRAVO/stories/1", new { name = "Changed", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/projects/BRAVO/stories/1")).StatusCode);
        Assert.Equal("ALPHA: One", (await client.GetFromJsonAsync<Story>("/api/v1/projects/ALPHA/stories/1"))!.Name);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/stories")).StatusCode);
    }

    [Fact]
    public async Task ValidatesTheFullPrefixedStoryName()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        var maxName = new string('a', 193);
        using var created = await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", new { name = maxName, description = "" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("ALPHA: " + maxName, (await created.Content.ReadFromJsonAsync<Story>())!.Name);
        var tooLong = new { name = new string('a', 194), description = "" };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories", tooLong)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1", tooLong)).StatusCode);
        using var alreadyPrefixed = await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1",
            new { name = "ALPHA: " + maxName, description = "" });
        Assert.Equal(HttpStatusCode.OK, alreadyPrefixed.StatusCode);
        Assert.Equal("ALPHA: " + maxName, (await alreadyPrefixed.Content.ReadFromJsonAsync<Story>())!.Name);
    }

    [Fact]
    public async Task StoryMetricsTrackRequestsDurationsAndSuccessfulChanges()
    {
        await using var app = CreateApplication(includeMetrics: true);
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects/ALPHA/stories")).StatusCode);
        client.Authenticate();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects/ALPHA/stories")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories",
            new { name = "Story", description = "", storyPoints = 4 })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/stories",
            new { name = "Private story", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects/ALPHA/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/stories/1",
            new { name = "Updated", description = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/stories/1/status",
            new { status = "In preparation" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/stories/1/sprint",
            new { sprintId = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/projects/ALPHA/stories/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/projects/ALPHA/stories/1")).StatusCode);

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
        MetricAssertions.HasValue(lines, "stories_api_changes_total", "3", "story_operation=\"update\"");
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
            builder.Services.AddApiMetrics(builder.Configuration);
        }
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
        builder.Services.AddExceptionHandler<InvalidStorySprintExceptionHandler>();
        builder.Services.AddTestAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddSingleton<StoryStore>();
        builder.Services.AddSingleton<IStoryRepository>(provider => provider.GetRequiredService<StoryStore>());
        builder.Services.AddSingleton<ISprintRepository>(provider => provider.GetRequiredService<StoryStore>());
        builder.Services.AddSingleton<IProjectRepository, StoryProjects>();
        builder.Services.AddScoped<IProjectService, ProjectService>();
        builder.Services.AddSingleton<ISprintStateChangedPublisher, TestSprintStateChangedPublisher>();
        builder.Services.AddScoped<ISprintService, SprintService>();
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

    private sealed class StoryStore : IStoryRepository, ISprintRepository
    {
        private readonly Dictionary<int, StoryEntity> stories = [];
        private readonly Dictionary<int, (int ProjectId, string State)> sprints = new()
        {
            [10] = (1, "New"), [11] = (1, "Closed"), [12] = (1, "Active"), [20] = (2, "New")
        };
        private int nextId = 1;
        public Action? BeforeStatusUpdate { get; set; }
        public void CloseSprint(int id) => sprints[id] = (sprints[id].ProjectId, "Closed");

        public Task<IReadOnlyList<StoryEntity>> GetStoriesAsync(int projectId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StoryEntity>>(stories.Values.Where(story => story.ProjectId == projectId).OrderBy(story => story.Id).ToArray());

        public Task<StoryEntity?> GetStoryByIdAsync(int projectId, int id, CancellationToken cancellationToken) =>
            Task.FromResult(stories.TryGetValue(id, out var story) && story.ProjectId == projectId
                ? new StoryEntity
                {
                    Id = story.Id, Name = story.Name, Description = story.Description,
                    ProjectId = story.ProjectId, SprintId = story.SprintId, Status = story.Status, StoryPoints = story.StoryPoints
                }
                : null);

        public Task<IReadOnlyList<StoryEntity>> GetStoriesBySprintIdAsync(int projectId, int sprintId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StoryEntity>>(stories.Values
                .Where(story => story.ProjectId == projectId && story.SprintId == sprintId).OrderBy(story => story.Id)
                .Select(story => new StoryEntity
                {
                    Id = story.Id, Name = story.Name, Description = story.Description,
                    ProjectId = story.ProjectId, SprintId = story.SprintId, Status = story.Status, StoryPoints = story.StoryPoints
                }).ToArray());

        public Task<SprintEntity?> GetSprintByIdAsync(int projectId, int id, CancellationToken cancellationToken) =>
            Task.FromResult(sprints.TryGetValue(id, out var sprint) && sprint.ProjectId == projectId
                ? new SprintEntity
                {
                    Id = id, Name = $"Sprint {id}", ProjectId = projectId, State = SprintStateValues.Parse(sprint.State)
                }
                : null);

        public Task<IReadOnlyList<SprintEntity>> GetSprintsByProjectIdAsync(int projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<SprintEntity> AddSprintAsync(SprintEntity sprint, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<SprintEntity> UpdateSprintAsync(SprintEntity sprint, CancellationToken cancellationToken, bool updateState = false) => throw new NotSupportedException();
        public Task<bool> DeleteSprintAsync(int projectId, int id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> SprintHasStoriesAsync(int projectId, int id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<SprintEntity?> GetSprintForUpdateAsync(int projectId, int id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> HasActiveSprintAsync(int projectId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<StoryEntity> AddStoryAsync(StoryEntity story, CancellationToken cancellationToken)
        {
            Validate(story);
            story.Id = nextId++;
            stories.Add(story.Id, story);
            return Task.FromResult(story);
        }

        public Task<StoryEntity> UpdateStoryAsync(StoryEntity story, CancellationToken cancellationToken,
            StoryStatus? expectedStatus = null, bool updateSprint = false, int? expectedSprintId = null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = stories[story.Id];
            if (expectedStatus.HasValue)
            {
                BeforeStatusUpdate?.Invoke();
                if (existing.Status != expectedStatus)
                    throw new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException();
                existing.Status = story.Status;
                return Task.FromResult(story);
            }
            if (updateSprint)
            {
                if (existing.SprintId != expectedSprintId)
                    throw new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException();
                existing.SprintId = story.SprintId;
                return Task.FromResult(story);
            }
            existing.Name = story.Name;
            existing.Description = story.Description;
            existing.StoryPoints = story.StoryPoints;
            return Task.FromResult(story);
        }

        public Task<bool> DeleteStoryAsync(int projectId, int id, CancellationToken cancellationToken) =>
            Task.FromResult(stories.TryGetValue(id, out var story) && story.ProjectId == projectId && stories.Remove(id));

        public Task<StoryEntity?> GetStoryForUpdateAsync(int projectId, int id, CancellationToken cancellationToken) =>
            GetStoryByIdAsync(projectId, id, cancellationToken);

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

    private sealed class StoryProjects : IProjectRepository
    {
        public Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult<ProjectEntity?>(key switch
            {
                "ALPHA" => new ProjectEntity { Id = 1, Key = key, Name = "Alpha", Description = "" },
                "BRAVO" => new ProjectEntity { Id = 2, Key = key, Name = "Bravo", Description = "" },
                _ => null
            });

        public Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProjectEntity> AddProjectAsync(ProjectEntity project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProjectEntity> UpdateProjectAsync(ProjectEntity project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectNameExistsAsync(string name, int? excludedProjectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectKeyExistsAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectHasSprintsAsync(int projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectHasStoriesAsync(int projectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
