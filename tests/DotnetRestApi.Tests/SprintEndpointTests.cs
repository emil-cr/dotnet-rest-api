using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using org.company.api;
using org.company.api.Endpoints.v1;
using org.company.api.Endpoints.v1.Models;
using org.company.api.Endpoints.v2;
using org.company.api.Middleware;
using org.company.business.Services;
using org.company.business.Messaging;
using org.company.data.Entities;
using org.company.data.Exceptions;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class SprintEndpointTests
{
    [Fact]
    public async Task ManagesSprintsAndTheirProjects()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        using var created = await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints",
            new { name = "Sprint 1", startDate = "2026-12-01", endDate = "2026-12-14", state = "Closed", projectId = 2 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.EndsWith("/api/v1/projects/ALPHA/sprints/1", created.Headers.Location?.ToString());
        var sprint = await created.Content.ReadFromJsonAsync<Sprint>();
        Assert.Equal(new Sprint(1, "Sprint 1", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "New", 1), sprint);
        Assert.Equal(sprint, await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/1"));
        Assert.Equal(sprint, Assert.Single((await client.GetFromJsonAsync<Sprint[]>("/api/v1/projects/ALPHA/sprints"))!));

        using var updated = await client.PutAsJsonAsync("/api/v1/projects/ALPHA/sprints/1",
            new { name = "Renamed", startDate = "2026-12-01", endDate = "2026-12-14", state = "Closed", projectId = 2 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(new Sprint(1, "Renamed", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "New", 1),
            await updated.Content.ReadFromJsonAsync<Sprint>());

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/BRAVO/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/projects/BRAVO/sprints/1", Payload("Other"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/projects/BRAVO/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/projects/ALPHA/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/ALPHA/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/sprints/1", Payload("Sprint 1"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/projects/ALPHA/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/sprints")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/v1/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/sprints/1", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v2/sprints")).StatusCode);
    }

    [Fact]
    public async Task EnforcesProjectScopedNamesAndExistingProject()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/BRAVO/sprints", Payload("SPRINT"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Other"))).StatusCode);
        using var duplicate = await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("SPRINT"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("A sprint with the same name already exists in this project.", await duplicate.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/sprints/3", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/v1/projects/NOPEE/sprints", Payload("Other"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/v1/projects/NOPEE/sprints/1", Payload("Other"))).StatusCode);
    }

    [Fact]
    public async Task ListsOnlySprintsBelongingToRequestedProject()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects/ALPHA/sprints")).StatusCode);
        client.Authenticate();

        Assert.Empty((await client.GetFromJsonAsync<Sprint[]>("/api/v1/projects/BRAVO/sprints"))!);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("First"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/BRAVO/sprints", Payload("Other project"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Second"))).StatusCode);

        var projectSprints = await client.GetFromJsonAsync<Sprint[]>("/api/v1/projects/ALPHA/sprints");
        Assert.NotNull(projectSprints);
        Assert.Equal(new[]
        {
            new Sprint(1, "First", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "New", 1),
            new Sprint(3, "Second", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "New", 1)
        }, projectSprints);
        var otherSprints = await client.GetFromJsonAsync<Sprint[]>("/api/v1/projects/BRAVO/sprints");
        Assert.Equal(2, Assert.Single(otherSprints!).Id);
        using var missingProject = await client.GetAsync("/api/v1/projects/NOPEE/sprints");
        Assert.Equal(HttpStatusCode.NotFound, missingProject.StatusCode);
        Assert.Contains("Project NOPEE was not found.", await missingProject.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/1/sprints")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v2/projects/ALPHA/sprints")).StatusCode);
    }

    [Fact]
    public async Task RejectsInvalidInputAndUnauthenticatedRequests()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects/ALPHA/sprints")).StatusCode);
        client.Authenticate();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload(" "))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload(new string('x', 201)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints",
            new { name = "Sprint", startDate = "2026-12-15", endDate = "2026-12-01" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints",
            new { name = "Sprint", startDate = "invalid", endDate = "2026-12-01" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints",
            new { name = "Sprint", endDate = "2026-12-01" })).StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/projects/ALPHA")]
    [InlineData("/api/v2/projects/ALPHA")]
    public async Task ProjectDeletionReportsSprintConflict(string path)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        using var response = await client.DeleteAsync(path);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("A project with sprints cannot be deleted.", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/v1/projects/BRAVO")]
    [InlineData("/api/v2/projects/BRAVO")]
    public async Task ProjectDeletionReportsStoryConflict(string path)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        using var response = await client.DeleteAsync(path);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("A project with stories cannot be deleted.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SprintWithStoriesCannotBeDeletedButCanBeUpdated()
    {
        await using var app = CreateApplication(sprintHasStories: true);
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync("/api/v1/projects/ALPHA/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/sprints/1", Payload("Renamed"))).StatusCode);
    }

    [Fact]
    public async Task ChangesStateOnlyThroughAllowedTransitions()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        var path = "/api/v1/projects/ALPHA/sprints/1/state";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PatchAsJsonAsync(path, new { state = "Active" })).StatusCode);
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { state = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync(path, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/BRAVO/sprints/1/state", new { state = "Active" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/NOPEE/sprints/1/state", new { state = "Active" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { state = "Closed" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { state = "active" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { state = "1" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync(path, new { state = "Active" })).StatusCode);
        Assert.Equal("Active", (await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/1"))!.State);
        using var updated = await client.PutAsJsonAsync("/api/v1/projects/ALPHA/sprints/1", new
        {
            name = "Updated",
            startDate = "2026-12-01",
            endDate = "2026-12-14",
            state = "Closed",
            projectId = 2
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(new Sprint(1, "Updated", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "Active", 1),
            await updated.Content.ReadFromJsonAsync<Sprint>());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { state = "New" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { state = "Active" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync(path, new { state = "Closed" })).StatusCode);
        Assert.Equal("Closed", (await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/1"))!.State);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync(path, new { state = "Active" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/sprints/99/state", new { state = "Active" })).StatusCode);
    }

    [Fact]
    public async Task DedicatedCloseEndpointOnlyClosesActiveSprints()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/v1/projects/ALPHA/sprints/1/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/sprints/1/state", new { state = "Active" })).StatusCode);

        using var closed = await client.PostAsync("/api/v1/projects/ALPHA/sprints/1/close", null);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal("Closed", (await closed.Content.ReadFromJsonAsync<Sprint>())!.State);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsync("/api/v1/projects/ALPHA/sprints/1/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/v1/projects/BRAVO/sprints/1/close", null)).StatusCode);
    }

    [Theory]
    [InlineData("POST", "activate")]
    [InlineData("PATCH", "activate")]
    [InlineData("PATCH", "state")]
    public async Task ActivationPublishesBeforeSavingAndReturnsActiveSprint(string method, string operation)
    {
        await using var app = CreateApplication(includeMetrics: true);
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        var publisher = Assert.IsType<TestSprintActivatedPublisher>(app.Services.GetRequiredService<ISprintActivatedPublisher>());
        publisher.BeforePublish = async message =>
        {
            Assert.Equal((1, 1), (message.ProjectId, message.SprintId));
            Assert.Equal("New", (await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/1"))!.State);
        };
        var store = Assert.IsType<SprintStore>(app.Services.GetRequiredService<ISprintRepository>());
        store.BeforeStateUpdate = state =>
        {
            Assert.Equal(SprintState.Active, state);
            Assert.Single(publisher.Messages);
        };
        using var request = new HttpRequestMessage(new HttpMethod(method), $"/api/v1/projects/ALPHA/sprints/1/{operation}");
        if (operation == "state")
            request.Content = JsonContent.Create(new { state = "Active" });
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new Sprint(1, "Sprint", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), "Active", 1),
            await response.Content.ReadFromJsonAsync<Sprint>());
        Assert.Single(publisher.Messages);
        if (operation == "activate")
        {
            var lines = (await client.GetStringAsync("/metrics")).Split('\n');
            MetricAssertions.HasValue(lines, "sprints_api_changes_total", "1", "sprint_operation=\"activate\"");
        }
    }

    [Theory]
    [InlineData("POST", "activate")]
    [InlineData("PATCH", "activate")]
    [InlineData("PATCH", "state")]
    public async Task ActivationRejectsAnotherActiveSprintInSameProject(string method, string operation)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        foreach (var (key, name) in new[] { ("ALPHA", "First"), ("ALPHA", "Second"), ("BRAVO", "Other project") })
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync($"/api/v1/projects/{key}/sprints", Payload(name))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/v1/projects/ALPHA/sprints/1/activate", null)).StatusCode);
        using var request = new HttpRequestMessage(new HttpMethod(method), $"/api/v1/projects/ALPHA/sprints/2/{operation}");
        if (operation == "state")
            request.Content = JsonContent.Create(new { state = "Active" });
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("already has an Active sprint", await response.Content.ReadAsStringAsync());
        Assert.Equal("New", (await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/2"))!.State);
        var publisher = app.Services.GetRequiredService<ISprintActivatedPublisher>();
        Assert.Single(Assert.IsType<TestSprintActivatedPublisher>(publisher).Messages);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/v1/projects/BRAVO/sprints/3/activate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/v1/projects/ALPHA/sprints/1/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/v1/projects/ALPHA/sprints/2/activate", null)).StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PATCH")]
    public async Task ActivationRequiresAuthenticationMatchingProjectAndNewState(string method)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        var path = "/api/v1/projects/ALPHA/sprints/1/activate";
        using var unauthenticated = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        foreach (var missingPath in new[] { "/api/v1/projects/BRAVO/sprints/1/activate", "/api/v1/projects/NOPEE/sprints/1/activate", "/api/v1/projects/ALPHA/sprints/99/activate" })
        {
            using var missing = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), missingPath));
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/v1/projects/ALPHA/sprints/1/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync(path, null)).StatusCode);
        Assert.Single(Assert.IsType<TestSprintActivatedPublisher>(app.Services.GetRequiredService<ISprintActivatedPublisher>()).Messages);
    }

    [Fact]
    public async Task FailedActivationPublishLeavesSprintNew()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        var publisher = Assert.IsType<TestSprintActivatedPublisher>(app.Services.GetRequiredService<ISprintActivatedPublisher>());
        publisher.Fail = true;
        var store = Assert.IsType<SprintStore>(app.Services.GetRequiredService<ISprintRepository>());
        store.BeforeStateUpdate = _ => Assert.Fail("State must not be saved after a publishing failure.");
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.PostAsync("/api/v1/projects/ALPHA/sprints/1/activate", null)).StatusCode);
        Assert.Equal("New", (await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/1"))!.State);
        Assert.Empty(publisher.Messages);
    }

    [Fact]
    public async Task StateChangeDetectsConcurrentTransition()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        var store = Assert.IsType<SprintStore>(app.Services.GetRequiredService<ISprintRepository>());
        store.SimulateConcurrentTransition = true;

        using var response = await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/sprints/1/state", new { state = "Active" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Only a New sprint", await response.Content.ReadAsStringAsync());
        Assert.Equal("Active", (await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/1"))!.State);
        Assert.Empty(Assert.IsType<TestSprintActivatedPublisher>(app.Services.GetRequiredService<ISprintActivatedPublisher>()).Messages);
    }

    [Theory]
    [InlineData(StoryStatus.New)]
    [InlineData(StoryStatus.InPreparation)]
    [InlineData(StoryStatus.Ready)]
    [InlineData(StoryStatus.Development)]
    [InlineData(StoryStatus.Test)]
    [InlineData(StoryStatus.Closed)]
    public async Task CloseRejectsAnyStoryThatIsNotCompleted(StoryStatus status)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/sprints/1/state", new { state = "Active" })).StatusCode);
        var stories = Assert.IsType<SprintStoryStore>(app.Services.GetRequiredService<IStoryRepository>());
        stories.Stories.AddRange([
            new StoryEntity { Id = 1, Name = "Completed", Description = "", ProjectId = 1, SprintId = 1, Status = StoryStatus.Completed },
            new StoryEntity { Id = 2, Name = "Incomplete", Description = "", ProjectId = 1, SprintId = 1, Status = status }
        ]);

        using var response = await client.PostAsync("/api/v1/projects/ALPHA/sprints/1/close", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("All stories in the sprint must be Completed", await response.Content.ReadAsStringAsync());
        Assert.Equal("Active", (await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/1"))!.State);
        Assert.Empty(Assert.IsType<TestSprintClosedPublisher>(app.Services.GetRequiredService<ISprintClosedPublisher>()).Messages);
    }

    [Theory]
    [InlineData("POST", "/close")]
    [InlineData("PATCH", "/close")]
    [InlineData("PATCH", "/state")]
    public async Task ClosePublishesBeforeSavingAndChecksOnlyAssignedStories(string method, string suffix)
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/sprints/1/state", new { state = "Active" })).StatusCode);
        var stories = Assert.IsType<SprintStoryStore>(app.Services.GetRequiredService<IStoryRepository>());
        stories.Stories.AddRange([
            new StoryEntity { Id = 1, Name = "Completed", Description = "", ProjectId = 1, SprintId = 1, Status = StoryStatus.Completed },
            new StoryEntity { Id = 2, Name = "Other sprint", Description = "", ProjectId = 1, SprintId = 2, Status = StoryStatus.New },
            new StoryEntity { Id = 3, Name = "Unassigned", Description = "", ProjectId = 1, Status = StoryStatus.New },
            new StoryEntity { Id = 4, Name = "Other project", Description = "", ProjectId = 2, SprintId = 1, Status = StoryStatus.New }
        ]);
        var publisher = Assert.IsType<TestSprintClosedPublisher>(app.Services.GetRequiredService<ISprintClosedPublisher>());
        var store = Assert.IsType<SprintStore>(app.Services.GetRequiredService<ISprintRepository>());
        publisher.BeforePublish = async message =>
        {
            Assert.Equal(SprintState.Active, (await store.GetSprintByIdAsync(1, 1, CancellationToken.None))!.State);
            Assert.Equal(1, message.SprintId);
            Assert.Equal(1, message.ProjectId);
            Assert.NotEqual(Guid.Empty, message.EventId);
        };
        store.BeforeStateUpdate = _ => Assert.Single(publisher.Messages);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/projects/ALPHA/sprints/1" + suffix);
        if (suffix == "/state")
        {
            request.Content = JsonContent.Create(new { state = "Closed" });
        }

        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Closed", (await response.Content.ReadFromJsonAsync<Sprint>())!.State);
        Assert.Single(publisher.Messages);
    }

    [Fact]
    public async Task FailedPublishLeavesSprintActive()
    {
        await using var app = CreateApplication();
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.Authenticate();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/sprints/1/state", new { state = "Active" })).StatusCode);
        var publisher = Assert.IsType<TestSprintClosedPublisher>(app.Services.GetRequiredService<ISprintClosedPublisher>());
        publisher.Fail = true;
        var store = Assert.IsType<SprintStore>(app.Services.GetRequiredService<ISprintRepository>());
        store.BeforeStateUpdate = _ => Assert.Fail("State must not be saved after a publishing failure.");

        using var response = await client.PostAsync("/api/v1/projects/ALPHA/sprints/1/close", null);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("Active", (await client.GetFromJsonAsync<Sprint>("/api/v1/projects/ALPHA/sprints/1"))!.State);
        Assert.Empty(publisher.Messages);
    }

    [Fact]
    public async Task SprintMetricsTrackOutcomesAndLabelOnlySuccessfulProjectLookups()
    {
        await using var app = CreateApplication(includeMetrics: true);
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/projects/SECRET/sprints")).StatusCode);
        client.Authenticate();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/projects/NOPEE/sprints")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects/ALPHA/sprints")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects/ALPHA/sprints")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects/BRAVO/sprints")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload(""))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/v1/projects/ALPHA/sprints", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/projects/ALPHA/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/projects/ALPHA/sprints/1", Payload("Sprint"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync("/api/v1/projects/ALPHA/sprints/1/state", new { state = "Active" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/projects/ALPHA/sprints/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/projects/ALPHA/sprints/1")).StatusCode);

        var lines = (await client.GetStringAsync("/metrics")).Split('\n');
        MetricAssertions.HasValue(lines, "sprints_api_requests_total", "1",
            "api_version=\"v1\"", "sprint_operation=\"list_by_project\"", "http_response_status_code=\"401\"");
        MetricAssertions.HasValue(lines, "sprints_api_requests_total", "1",
            "api_version=\"v1\"", "sprint_operation=\"list_by_project\"", "http_response_status_code=\"404\"");
        MetricAssertions.HasValue(lines, "sprints_api_requests_total", "2",
            "api_version=\"v1\"", "sprint_operation=\"list_by_project\"", "http_response_status_code=\"200\"", "project_id=\"1\"");
        MetricAssertions.HasValue(lines, "sprints_api_requests_total", "1",
            "api_version=\"v1\"", "sprint_operation=\"list_by_project\"", "http_response_status_code=\"200\"", "project_id=\"2\"");
        MetricAssertions.HasValue(lines, "sprints_api_request_duration_seconds_count", "2",
            "api_version=\"v1\"", "sprint_operation=\"list_by_project\"", "project_id=\"1\"");
        var failedDuration = Assert.Single(lines, line =>
            line.StartsWith("sprints_api_request_duration_seconds_count{", StringComparison.Ordinal)
            && line.Contains("sprint_operation=\"list_by_project\"", StringComparison.Ordinal)
            && !line.Contains("project_id=", StringComparison.Ordinal));
        Assert.EndsWith("} 2", failedDuration.TrimEnd('\r'));
        MetricAssertions.HasValue(lines, "sprints_api_requests_total", "1",
            "sprint_operation=\"get\"", "http_response_status_code=\"200\"");
        MetricAssertions.HasValue(lines, "sprints_api_requests_total", "1",
            "sprint_operation=\"create\"", "http_response_status_code=\"400\"");
        MetricAssertions.HasValue(lines, "sprints_api_requests_total", "1",
            "sprint_operation=\"create\"", "http_response_status_code=\"409\"");
        MetricAssertions.HasValue(lines, "sprints_api_request_duration_seconds_count", "3", "sprint_operation=\"create\"");
        MetricAssertions.HasValue(lines, "sprints_api_changes_total", "1", "sprint_operation=\"create\"");
        MetricAssertions.HasValue(lines, "sprints_api_changes_total", "2", "sprint_operation=\"update\"");
        MetricAssertions.HasValue(lines, "sprints_api_changes_total", "1", "sprint_operation=\"delete\"");
        Assert.Contains(lines, line => line.StartsWith("sprints_api_request_duration_seconds_bucket{", StringComparison.Ordinal)
            && line.Contains("sprint_operation=\"list_by_project\"", StringComparison.Ordinal)
            && line.Contains("project_id=\"1\"", StringComparison.Ordinal)
            && line.Contains("le=\"0.1\"", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.StartsWith("sprints_api_", StringComparison.Ordinal)
            && line.Contains("project_id=", StringComparison.Ordinal)
            && (line.Contains("http_response_status_code=\"401\"", StringComparison.Ordinal)
                || line.Contains("http_response_status_code=\"404\"", StringComparison.Ordinal)
                || !line.Contains("sprint_operation=\"list_by_project\"", StringComparison.Ordinal)));
        Assert.DoesNotContain("SECRET", string.Join('\n', lines));
        Assert.DoesNotContain("NOPEE", string.Join('\n', lines));
    }

    private static object Payload(string name) =>
        new { name, startDate = "2026-12-01", endDate = "2026-12-14" };

    private static WebApplication CreateApplication(bool sprintHasStories = false, bool includeMetrics = false)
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
        builder.Services.AddTestAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddSingleton<ISprintRepository>(new SprintStore(sprintHasStories));
        builder.Services.AddSingleton<IProjectRepository, ProjectWithSprintsStore>();
        builder.Services.AddSingleton<IStoryRepository, SprintStoryStore>();
        builder.Services.AddSingleton<ISprintClosedPublisher, TestSprintClosedPublisher>();
        builder.Services.AddSingleton<ISprintActivatedPublisher, TestSprintActivatedPublisher>();
        builder.Services.AddScoped<ISprintService, SprintService>();
        builder.Services.AddScoped<IProjectService, ProjectService>();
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
        var v1 = app.MapGroup("/api/v1");
        v1.MapSprints();
        v1.MapProjects();
        app.MapGroup("/api/v2").MapProjectsV2();
        return app;
    }

    private sealed class SprintStore(bool hasStories) : ISprintRepository
    {
        private readonly Dictionary<int, SprintEntity> sprints = [];
        private int nextId = 1;
        public bool SimulateConcurrentTransition { get; set; }
        public Action<SprintState>? BeforeStateUpdate { get; set; }

        public Task<IReadOnlyList<SprintEntity>> GetSprintsByProjectIdAsync(int projectId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SprintEntity>>(sprints.Values.Where(sprint => sprint.ProjectId == projectId).ToArray());

        public Task<SprintEntity?> GetSprintByIdAsync(int projectId, int id, CancellationToken cancellationToken) =>
            Task.FromResult(sprints.TryGetValue(id, out var sprint) && sprint.ProjectId == projectId
                ? new SprintEntity
                {
                    Id = sprint.Id,
                    ProjectId = sprint.ProjectId,
                    Name = sprint.Name,
                    StartDate = sprint.StartDate,
                    EndDate = sprint.EndDate,
                    State = sprint.State
                }
                : null);

        public Task<SprintEntity> AddSprintAsync(
            string name, DateOnly startDate, DateOnly endDate, SprintState state, int projectId, CancellationToken cancellationToken)
        {
            Validate(name, projectId, null);
            var sprint = new SprintEntity { Id = nextId++, Name = name, StartDate = startDate, EndDate = endDate, State = state, ProjectId = projectId };
            sprints.Add(sprint.Id, sprint);
            return Task.FromResult(sprint);
        }

        public Task<SprintEntity?> UpdateSprintAsync(
            int projectId, int id, string name, DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken)
        {
            if (!sprints.TryGetValue(id, out var sprint) || sprint.ProjectId != projectId)
            {
                return Task.FromResult<SprintEntity?>(null);
            }

            Validate(name, projectId, id);
            sprint.Name = name;
            sprint.StartDate = startDate;
            sprint.EndDate = endDate;
            return Task.FromResult<SprintEntity?>(sprint);
        }

        public Task<bool> UpdateSprintStateAsync(
            int projectId, int id, SprintState expectedState, SprintState state, CancellationToken cancellationToken)
        {
            if (!sprints.TryGetValue(id, out var sprint) || sprint.ProjectId != projectId || sprint.State != expectedState)
            {
                return Task.FromResult(false);
            }
            if (SimulateConcurrentTransition)
            {
                sprint.State = state;
                return Task.FromResult(false);
            }
            BeforeStateUpdate?.Invoke(state);
            sprint.State = state;
            return Task.FromResult(true);
        }

        public async Task<(SprintEntity? Sprint, SprintActivationError Error)> ActivateSprintAsync(
            int projectId, int id, Func<SprintEntity, CancellationToken, Task> beforeSave, CancellationToken cancellationToken)
        {
            if (SimulateConcurrentTransition && sprints.TryGetValue(id, out var existing) && existing.ProjectId == projectId)
                existing.State = SprintState.Active;
            var sprint = await GetSprintByIdAsync(projectId, id, cancellationToken);
            if (sprint is null)
                return (null, SprintActivationError.SprintNotFound);
            if (sprint.State != SprintState.New)
                return (null, SprintActivationError.SprintNotNew);
            if (sprints.Values.Any(item => item.ProjectId == projectId && item.State == SprintState.Active))
                return (null, SprintActivationError.ActiveSprintExists);
            await beforeSave(sprint, cancellationToken);
            BeforeStateUpdate?.Invoke(SprintState.Active);
            sprints[id].State = SprintState.Active;
            sprint.State = SprintState.Active;
            return (sprint, SprintActivationError.None);
        }

        public Task<bool> DeleteSprintAsync(int projectId, int id, CancellationToken cancellationToken)
        {
            if (!sprints.TryGetValue(id, out var sprint) || sprint.ProjectId != projectId)
            {
                return Task.FromResult(false);
            }
            if (hasStories)
            {
                throw new SprintHasStoriesException(new InvalidOperationException("database detail"));
            }
            return Task.FromResult(sprints.Remove(id));
        }

        private void Validate(string name, int projectId, int? id)
        {
            if (projectId is not (1 or 2))
            {
                throw new SprintProjectNotFoundException(projectId, new InvalidOperationException("database detail"));
            }

            if (sprints.Values.Any(sprint => sprint.Id != id && sprint.ProjectId == projectId
                && string.Equals(sprint.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DuplicateSprintNameException(new InvalidOperationException("database detail"));
            }
        }
    }

    private sealed class ProjectWithSprintsStore : IProjectRepository
    {
        public Task<bool> DeleteProjectAsync(string key, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Deletion must not be attempted for projects with dependencies");

        public Task<bool> ProjectHasSprintsAsync(int projectId, CancellationToken cancellationToken) =>
            Task.FromResult(projectId == 1);
        public Task<bool> ProjectHasStoriesAsync(int projectId, CancellationToken cancellationToken) =>
            Task.FromResult(projectId == 2);

        public Task<IReadOnlyList<ProjectEntity>> GetProjectsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProjectEntity?> GetProjectByKeyAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult<ProjectEntity?>(key switch
            {
                "ALPHA" => new ProjectEntity { Id = 1, Key = key, Name = "Project 1", Description = "" },
                "BRAVO" => new ProjectEntity { Id = 2, Key = key, Name = "Project 2", Description = "" },
                _ => null
            });
        public Task<ProjectEntity> AddProjectAsync(ProjectEntity project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProjectEntity> UpdateProjectAsync(ProjectEntity project, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectNameExistsAsync(string name, int? excludedProjectId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> ProjectKeyExistsAsync(string key, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}