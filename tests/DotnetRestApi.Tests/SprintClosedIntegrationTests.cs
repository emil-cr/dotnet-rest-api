using System.Net;
using System.Net.Http.Json;
using System.Data.Common;
using System.Text.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using org.company.api;
using org.company.api.Endpoints.v1;
using org.company.api.Endpoints.v1.Models;
using org.company.api.Middleware;
using org.company.business;
using org.company.business.Exceptions;
using org.company.business.Messaging;
using org.company.business.Services;
using org.company.data;
using org.company.data.Entities;
using org.company.data.Repositories;
using Xunit;

namespace org.company.tests;

public sealed class SprintClosedIntegrationTests
{
    [SprintClosedInfrastructureFact]
    public async Task SprintDeletionPrechecksAreScopedAndForeignKeyErrorsPropagate()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var repository = new SprintRepository(context, NullLogger<SprintRepository>.Instance);
        var service = new SprintService(repository,
            new ProjectService(new ProjectRepository(context, NullLogger<ProjectRepository>.Instance), NullLogger<ProjectService>.Instance),
            new StoryRepository(context, NullLogger<StoryRepository>.Instance),
            new TestSprintStateChangedPublisher(), NullLogger<SprintService>.Instance);
        var protectedSprint = await context.Sprints.OrderBy(sprint => sprint.Id).FirstAsync();
        var emptyProject = await context.Projects.SingleAsync(project => project.Key == "DFPRJ");

        Assert.True(await repository.SprintHasStoriesAsync(protectedSprint.ProjectId, protectedSprint.Id, CancellationToken.None));
        Assert.False(await repository.SprintHasStoriesAsync(emptyProject.Id, protectedSprint.Id, CancellationToken.None));
        var conflict = await Assert.ThrowsAsync<ConflictException>(() =>
            service.DeleteAsync("DNAPI", protectedSprint.Id, CancellationToken.None));
        Assert.Equal("A sprint with stories cannot be deleted.", conflict.Message);
        Assert.Null(conflict.InnerException);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.DeleteAsync("DFPRJ", protectedSprint.Id, CancellationToken.None));
        var databaseError = await Assert.ThrowsAsync<PostgresException>(() =>
            repository.DeleteSprintAsync(protectedSprint.ProjectId, protectedSprint.Id, CancellationToken.None));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, databaseError.SqlState);
        Assert.Equal(CatalogDbContext.StorySprintForeignKey, databaseError.ConstraintName);

        var emptySprint = await repository.AddSprintAsync(new SprintEntity
        {
            ProjectId = emptyProject.Id, Name = "Empty sprint",
            StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 14), State = SprintState.New
        }, CancellationToken.None);
        Assert.False(await repository.SprintHasStoriesAsync(emptyProject.Id, emptySprint.Id, CancellationToken.None));
        await service.DeleteAsync("DFPRJ", emptySprint.Id, CancellationToken.None);
        Assert.Null(await repository.GetSprintByIdAsync(emptyProject.Id, emptySprint.Id, CancellationToken.None));
        Assert.False(await repository.DeleteSprintAsync(emptyProject.Id, emptySprint.Id, CancellationToken.None));
    }

    [SprintClosedInfrastructureFact]
    public async Task SprintEntityUpdatesPersistWithoutOverwritingConcurrentStateChanges()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var repository = new SprintRepository(context, NullLogger<SprintRepository>.Instance);
        var project = await context.Projects.SingleAsync(project => project.Key == "DFPRJ");
        var sprint = await repository.AddSprintAsync(new SprintEntity
        {
            ProjectId = project.Id,
            Name = "Editable sprint",
            StartDate = new DateOnly(2026, 12, 1),
            EndDate = new DateOnly(2026, 12, 14),
            State = SprintState.New
        }, CancellationToken.None);
        var entity = await repository.GetSprintByIdAsync(project.Id, sprint.Id, CancellationToken.None);
        Assert.NotNull(entity);
        entity.Name = "Renamed sprint";
        entity.StartDate = entity.StartDate.AddDays(14);
        entity.EndDate = entity.EndDate.AddDays(14);
        Assert.Equal(1, await context.Sprints
            .Where(item => item.ProjectId == project.Id && item.Id == sprint.Id && item.State == SprintState.New)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.State, SprintState.Active)));

        await using var updateContext = database.CreateContext();
        var updateRepository = new SprintRepository(updateContext, NullLogger<SprintRepository>.Instance);
        var updated = await updateRepository.UpdateSprintAsync(entity, CancellationToken.None);

        Assert.Same(entity, updated);
        var stored = await updateRepository.GetSprintByIdAsync(project.Id, sprint.Id, CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal(SprintState.Active, stored.State);
        Assert.Equal(entity.Name, stored.Name);
        Assert.Equal(entity.StartDate, stored.StartDate);
        Assert.Equal(entity.EndDate, stored.EndDate);
    }

    [SprintClosedInfrastructureFact]
    public async Task StoryEntityUpdatesPreserveConcurrentStatusAndSprintAssignmentChanges()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var sprints = new[] { "Original assignment", "Concurrent assignment" }.Select(name => new SprintEntity
        {
            Name = name, ProjectId = 1, State = SprintState.New,
            StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 14)
        }).ToArray();
        context.Sprints.AddRange(sprints);
        await context.SaveChangesAsync();
        var repository = new StoryRepository(context, NullLogger<StoryRepository>.Instance);
        var story = await repository.AddStoryAsync(new StoryEntity
        {
            Name = "Editable story", Description = "Original details", ProjectId = 1,
            SprintId = sprints[0].Id, Status = StoryStatus.New, StoryPoints = 8
        }, CancellationToken.None);
        var entity = await repository.GetStoryByIdAsync(1, story.Id, CancellationToken.None);
        Assert.NotNull(entity);
        entity.Name = "Renamed story";
        entity.Description = "Updated details";
        entity.StoryPoints = null;
        Assert.Equal(1, await context.Stories.Where(item => item.ProjectId == 1 && item.Id == story.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Status, StoryStatus.Ready)
                .SetProperty(item => item.SprintId, sprints[1].Id)));

        await using var updateContext = database.CreateContext();
        var updateRepository = new StoryRepository(updateContext, NullLogger<StoryRepository>.Instance);
        var updated = await updateRepository.UpdateStoryAsync(entity, CancellationToken.None);
        Assert.Same(entity, updated);
        var stored = await updateRepository.GetStoryByIdAsync(1, story.Id, CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal(StoryStatus.Ready, stored.Status);
        Assert.Equal(sprints[1].Id, stored.SprintId);
        Assert.Equal(entity.Name, stored.Name);
        Assert.Equal(entity.Description, stored.Description);
        Assert.Null(stored.StoryPoints);
    }

    [SprintClosedInfrastructureFact]
    public async Task StoryServiceRejectsConcurrentAssignmentsAndUnassigningFromClosedSprint()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var sprints = new[] { "First assignment", "Second assignment" }.Select(name => new SprintEntity
        {
            Name = name, ProjectId = 1, State = SprintState.New,
            StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 14)
        }).ToArray();
        context.Sprints.AddRange(sprints);
        await context.SaveChangesAsync();
        var story = new StoryEntity
        {
            Name = "Assignable story", Description = "Preserve details",
            ProjectId = 1, Status = StoryStatus.Development, StoryPoints = 8
        };
        context.Stories.Add(story);
        await context.SaveChangesAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBusinessServices(database.ConnectionString);
        services.AddSingleton<ISprintStateChangedPublisher, TestSprintStateChangedPublisher>();
        await using var provider = services.BuildServiceProvider();

        async Task<Exception?> AssignAsync(int sprintId)
        {
            await using var scope = provider.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<IStoryService>();
            return await Record.ExceptionAsync(() => service.UpdateSprintAsync("DFPRJ", story.Id, sprintId, CancellationToken.None));
        }

        var outcomes = await Task.WhenAll(sprints.Select(sprint => AssignAsync(sprint.Id)));
        Assert.Single(outcomes, outcome => outcome is null);
        Assert.IsType<ConflictException>(Assert.Single(outcomes, outcome => outcome is not null));
        var stored = await context.Stories.AsNoTracking().SingleAsync(item => item.Id == story.Id);
        Assert.Contains(stored.SprintId, sprints.Select(sprint => (int?)sprint.Id));
        Assert.Equal((story.Name, story.Description, story.Status, story.StoryPoints),
            (stored.Name, stored.Description, stored.Status, stored.StoryPoints));
        Assert.Equal(1, await context.Sprints.Where(item => item.Id == stored.SprintId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.State, SprintState.Closed)));

        await using var scope = provider.CreateAsyncScope();
        var storyService = scope.ServiceProvider.GetRequiredService<IStoryService>();
        var unchanged = await storyService.UpdateSprintAsync("DFPRJ", story.Id, stored.SprintId, CancellationToken.None);
        Assert.Equal(stored.SprintId, unchanged.SprintId);
        await Assert.ThrowsAsync<ConflictException>(() =>
            storyService.UpdateSprintAsync("DFPRJ", story.Id, null, CancellationToken.None));
        Assert.Equal(stored.SprintId, await context.Stories.AsNoTracking()
            .Where(item => item.Id == story.Id).Select(item => item.SprintId).SingleAsync());
    }

    [SprintClosedInfrastructureFact]
    public async Task StoryStatusUpdatesPreserveConcurrentMetadataAndRejectStaleTransitions()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var sprint = new SprintEntity
        {
            Name = "Assigned sprint", ProjectId = 1, State = SprintState.New,
            StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 14)
        };
        context.Sprints.Add(sprint);
        var story = new StoryEntity
        {
            Name = "Original", Description = "Original details", ProjectId = 1, Status = StoryStatus.New, StoryPoints = 3
        };
        context.Stories.Add(story);
        await context.SaveChangesAsync();
        await using var updateContext = database.CreateContext();
        var repository = new StoryRepository(updateContext, NullLogger<StoryRepository>.Instance);
        var entity = (await repository.GetStoryByIdAsync(1, story.Id, CancellationToken.None))!;
        await context.Stories.Where(item => item.Id == story.Id).ExecuteUpdateAsync(setters => setters
            .SetProperty(item => item.Name, "Concurrent name")
            .SetProperty(item => item.Description, "Concurrent details")
            .SetProperty(item => item.StoryPoints, 8)
            .SetProperty(item => item.SprintId, sprint.Id));

        entity.Status = StoryStatus.InPreparation;
        Assert.Same(entity, await repository.UpdateStoryAsync(entity, CancellationToken.None, expectedStatus: StoryStatus.New));
        var stored = await context.Stories.AsNoTracking().SingleAsync(item => item.Id == story.Id);
        Assert.Equal(("Concurrent name", "Concurrent details", (int?)8, (int?)sprint.Id, StoryStatus.InPreparation),
            (stored.Name, stored.Description, stored.StoryPoints, stored.SprintId, stored.Status));

        await context.Stories.Where(item => item.Id == story.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, StoryStatus.Closed));
        entity.Status = StoryStatus.Ready;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            repository.UpdateStoryAsync(entity, CancellationToken.None, expectedStatus: StoryStatus.InPreparation));
        Assert.Equal(StoryStatus.Closed, await context.Stories.AsNoTracking()
            .Where(item => item.Id == story.Id).Select(item => item.Status).SingleAsync());
    }

    [SprintClosedInfrastructureFact]
    public async Task ProjectDeletionPrechecksAreScopedAndForeignKeysRemainEnforced()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var repository = new ProjectRepository(context, NullLogger<ProjectRepository>.Instance);
        var service = new ProjectService(repository, NullLogger<ProjectService>.Instance);
        var emptyProject = await repository.GetProjectByKeyAsync("DFPRJ", CancellationToken.None);
        Assert.NotNull(emptyProject);
        Assert.False(await repository.ProjectHasSprintsAsync(emptyProject.Id, CancellationToken.None));
        Assert.False(await repository.ProjectHasStoriesAsync(emptyProject.Id, CancellationToken.None));
        await service.DeleteAsync("DFPRJ", CancellationToken.None);
        Assert.False(await repository.ProjectKeyExistsAsync("DFPRJ", CancellationToken.None));

        var sprintConflict = await Assert.ThrowsAsync<ConflictException>(() =>
            service.DeleteAsync("DNAPI", CancellationToken.None));
        Assert.Equal("A project with sprints cannot be deleted.", sprintConflict.Message);
        Assert.Null(sprintConflict.InnerException);
        var sprintDatabaseError = await Assert.ThrowsAsync<PostgresException>(() =>
            repository.DeleteProjectAsync("DNAPI", CancellationToken.None));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, sprintDatabaseError.SqlState);
        Assert.Equal(CatalogDbContext.SprintProjectForeignKey, sprintDatabaseError.ConstraintName);

        var storyProject = await repository.AddProjectAsync(
            new ProjectEntity { Key = "STORY", Name = "Story-only project", Description = "Description" }, CancellationToken.None);
        context.Stories.Add(new StoryEntity { ProjectId = storyProject.Id, Name = "Story", Description = "Description" });
        await context.SaveChangesAsync();
        Assert.False(await repository.ProjectHasSprintsAsync(storyProject.Id, CancellationToken.None));
        Assert.True(await repository.ProjectHasStoriesAsync(storyProject.Id, CancellationToken.None));

        var storyConflict = await Assert.ThrowsAsync<ConflictException>(() =>
            service.DeleteAsync("STORY", CancellationToken.None));
        Assert.Equal("A project with stories cannot be deleted.", storyConflict.Message);
        Assert.Null(storyConflict.InnerException);
        var storyDatabaseError = await Assert.ThrowsAsync<PostgresException>(() =>
            repository.DeleteProjectAsync("STORY", CancellationToken.None));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, storyDatabaseError.SqlState);
        Assert.Equal(CatalogDbContext.StoryProjectForeignKey, storyDatabaseError.ConstraintName);
        Assert.True(await repository.ProjectKeyExistsAsync("STORY", CancellationToken.None));
    }

    [SprintClosedInfrastructureFact]
    public async Task ProjectDuplicateChecksUseDatabaseNormalizationAndExcludeUpdatedProject()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var repository = new ProjectRepository(context, NullLogger<ProjectRepository>.Instance);
        var project = await repository.AddProjectAsync(
            new ProjectEntity { Key = "ALPHA", Name = "O'Reilly_%", Description = "Description" }, CancellationToken.None);

        Assert.True(await repository.ProjectNameExistsAsync("O'REILLY_%", null, CancellationToken.None));
        Assert.False(await repository.ProjectNameExistsAsync("o'reilly_%", project.Id, CancellationToken.None));
        Assert.True(await repository.ProjectNameExistsAsync("o'reilly_%", project.Id + 1, CancellationToken.None));
        Assert.False(await repository.ProjectNameExistsAsync("O'ReillyXY", null, CancellationToken.None));
        Assert.True(await repository.ProjectKeyExistsAsync("ALPHA", CancellationToken.None));
        Assert.False(await repository.ProjectKeyExistsAsync("BRAVO", CancellationToken.None));
    }

    [SprintClosedInfrastructureFact]
    public async Task SeparateMigrationsCreateAndSeedEachTableAndCanBeReapplied()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var applied = (await context.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(new[] { "CreateProjects", "CreateSprints", "CreateStories", "SeedProjects", "SeedSprints", "SeedStories", "CompleteActiveSprintStories" },
            applied.Select(migration => migration[(migration.IndexOf('_') + 1)..]));
        var projects = await context.Projects.OrderBy(project => project.Id).ToArrayAsync();
        Assert.Equal(new[] { "Default project", "Dot net rest api project" }, projects.Select(project => project.Name));
        Assert.Equal(new[] { "DFPRJ", "DNAPI" }, projects.Select(project => project.Key));
        Assert.All(projects, project =>
        {
            Assert.Equal(project.Name, project.Description);
        });
        var sprints = await context.Sprints.OrderBy(sprint => sprint.StartDate).ToArrayAsync();
        Assert.Equal(11, sprints.Length);
        var today = await context.Database.SqlQuery<DateOnly>($"SELECT CURRENT_DATE AS \"Value\"").SingleAsync();
        var stories = await context.Stories.ToArrayAsync();
        Assert.Equal(66, stories.Length);
        for (var index = 0; index < sprints.Length; index++)
        {
            var sprint = sprints[index];
            Assert.Equal(projects[1].Id, sprint.ProjectId);
            Assert.Equal(new DateOnly(2026, 11, 3).AddDays(index * 14), sprint.StartDate);
            Assert.Equal(sprint.StartDate.AddDays(13), sprint.EndDate);
            Assert.Equal(today < sprint.StartDate ? SprintState.New
                : today > sprint.EndDate ? SprintState.Closed : SprintState.Active, sprint.State);
            var assigned = stories.Where(story => story.SprintId == sprint.Id).ToArray();
            Assert.Equal(6, assigned.Length);
            Assert.Equal(50, assigned.Sum(story => story.StoryPoints));
            Assert.All(assigned, story =>
            {
                Assert.StartsWith(projects[1].Key + ": ", story.Name);
                Assert.Equal(projects[1].Id, story.ProjectId);
                Assert.False(string.IsNullOrWhiteSpace(story.Description));
            });
            if (sprint.State == SprintState.Closed)
            {
                Assert.All(assigned, story => Assert.Equal(StoryStatus.Closed, story.Status));
            }
            else if (sprint.State == SprintState.Active)
            {
                Assert.All(assigned, story => Assert.Equal(StoryStatus.Completed, story.Status));
            }
            else
            {
                Assert.Equal(3, assigned.Count(story => story.Status == StoryStatus.New));
                Assert.Equal(3, assigned.Count(story => story.Status == StoryStatus.InPreparation));
            }
        }

        await context.Database.MigrateAsync();
        Assert.Equal(2, await context.Projects.CountAsync());
        Assert.Equal(11, await context.Sprints.CountAsync());
        Assert.Equal(66, await context.Stories.CountAsync());
        await context.GetService<IMigrator>().MigrateAsync(applied[2]);
        await context.Database.MigrateAsync();
        Assert.Equal(2, await context.Projects.CountAsync());
        Assert.Equal(11, await context.Sprints.CountAsync());
        Assert.Equal(66, await context.Stories.CountAsync());
        await context.GetService<IMigrator>().MigrateAsync("0");
        var remaining = await context.Database.SqlQuery<int>($"""
            SELECT count(*)::integer AS "Value"
            FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN ('Projects', 'Sprints', 'stories')
            """).SingleAsync();
        Assert.Equal(0, remaining);
        for (var index = 0; index < applied.Length; index++)
        {
            await context.GetService<IMigrator>().MigrateAsync(applied[index]);
            var tables = await context.Database.SqlQuery<int>($"""
                SELECT count(*)::integer AS "Value"
                FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name IN ('Projects', 'Sprints', 'stories')
                """).SingleAsync();
            Assert.Equal(Math.Min(index + 1, 3), tables);
            var activeIndexes = await context.Database.SqlQuery<int>($"""
                SELECT count(*)::integer AS "Value"
                FROM pg_indexes
                WHERE schemaname = 'public' AND tablename = 'Sprints'
                  AND indexname = {CatalogDbContext.SprintActiveUniqueIndex}
                  AND indexdef LIKE 'CREATE UNIQUE INDEX%'
                """).SingleAsync();
            Assert.Equal(index >= 1 ? 1 : 0, activeIndexes);
            Assert.Equal(index >= 3 ? 2 : 0, await context.Projects.CountAsync());
            if (index >= 1)
            {
                Assert.Equal(index >= 4 ? 11 : 0, await context.Sprints.CountAsync());
            }
            if (index >= 2)
            {
                Assert.Equal(index >= 5 ? 66 : 0, await context.Stories.CountAsync());
            }
        }
    }

    [SprintClosedInfrastructureFact]
    public async Task CompletesOnlyStoriesInActiveSprintsAndPreservesTheirOtherFields()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var migrations = (await context.Database.GetAppliedMigrationsAsync()).ToArray();
        await context.GetService<IMigrator>().MigrateAsync(migrations.Single(migration => migration.EndsWith("_SeedStories", StringComparison.Ordinal)));
        var sprints = new[] { SprintState.Active, SprintState.New, SprintState.Closed }
            .Select(state => new SprintEntity
            {
                Name = $"Migration test {state}", ProjectId = 1, State = state,
                StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 14)
            }).ToArray();
        context.Sprints.AddRange(sprints);
        await context.SaveChangesAsync();
        foreach (var status in Enum.GetValues<StoryStatus>())
        {
            context.Stories.Add(new StoryEntity
            {
                Name = $"DFPRJ: {status}", Description = "Preserve details", ProjectId = 1,
                SprintId = sprints[0].Id, Status = status, StoryPoints = 8
            });
        }
        context.Stories.AddRange(
            new StoryEntity
            {
                Name = "New sprint story", Description = "", ProjectId = 1,
                SprintId = sprints[1].Id, Status = StoryStatus.Development
            },
            new StoryEntity
            {
                Name = "Closed sprint story", Description = "", ProjectId = 1,
                SprintId = sprints[2].Id, Status = StoryStatus.Closed
            },
            new StoryEntity
            {
                Name = "Unassigned story", Description = "", ProjectId = 1, Status = StoryStatus.Test
            });
        await context.SaveChangesAsync();
        var before = await context.Stories.AsNoTracking().Where(story => story.ProjectId == 1)
            .OrderBy(story => story.Id).ToArrayAsync();

        await context.Database.MigrateAsync();
        var after = await context.Stories.AsNoTracking().Where(story => story.ProjectId == 1)
            .OrderBy(story => story.Id).ToArrayAsync();
        Assert.Equal(before.Length, after.Length);
        for (var index = 0; index < before.Length; index++)
        {
            var expected = before[index];
            var actual = after[index];
            Assert.Equal(expected.SprintId == sprints[0].Id ? StoryStatus.Completed : expected.Status, actual.Status);
            Assert.Equal((expected.Id, expected.Name, expected.Description, expected.ProjectId, expected.SprintId, expected.StoryPoints),
                (actual.Id, actual.Name, actual.Description, actual.ProjectId, actual.SprintId, actual.StoryPoints));
        }
        Assert.Equal(new[] { SprintState.Active, SprintState.New, SprintState.Closed },
            await context.Sprints.AsNoTracking().Where(sprint => sprint.ProjectId == 1)
                .OrderBy(sprint => sprint.Id).Select(sprint => sprint.State).ToArrayAsync());
    }

    [SprintClosedInfrastructureFact]
    public async Task CreateStoriesAllowsReadyBeforeSeedsAndPreservesItDuringLaterMigrations()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        var migrations = (await context.Database.GetAppliedMigrationsAsync()).ToArray();
        await context.GetService<IMigrator>().MigrateAsync("0");
        await context.GetService<IMigrator>().MigrateAsync(migrations.Single(migration => migration.EndsWith("_CreateStories", StringComparison.Ordinal)));
        var project = new ProjectEntity { Key = "RDYPR", Name = "Ready project", Description = "" };
        context.Projects.Add(project);
        await context.SaveChangesAsync();
        var readyStory = new StoryEntity
        {
            Name = "Ready story", Description = "Preserve details", ProjectId = project.Id,
            Status = StoryStatus.Ready, StoryPoints = 5
        };
        context.Stories.Add(readyStory);
        await context.SaveChangesAsync();
        var before = await context.Stories.AsNoTracking().SingleAsync();
        Assert.Equal(StoryStatus.Ready, before.Status);

        await context.Database.MigrateAsync();
        var after = await context.Stories.AsNoTracking().SingleAsync(story => story.Id == readyStory.Id);
        Assert.Equal(StoryStatus.Ready, after.Status);
        Assert.Equal((before.Id, before.Name, before.Description, before.ProjectId, before.SprintId, before.StoryPoints),
            (after.Id, after.Name, after.Description, after.ProjectId, after.SprintId, after.StoryPoints));
    }

    [SprintClosedInfrastructureFact]
    public Task ConsumerReplaysFailedUpdatesAndClosesOnlyMatchingStories() =>
        VerifyConsumerReplaysFailedUpdatesAsync(activated: false);

    [SprintClosedInfrastructureFact]
    public Task ActivatedConsumerReplaysFailedUpdatesAndReadiesOnlyMatchingStories() =>
        VerifyConsumerReplaysFailedUpdatesAsync(activated: true);

    private static async Task VerifyConsumerReplaysFailedUpdatesAsync(bool activated)
    {
        await using var database = await TestDatabase.CreateAsync();
        var topic = "sprint-state-changed-listener-" + Guid.NewGuid().ToString("N");
        var group = Guid.NewGuid().ToString("N");
        var bootstrapServers = Environment.GetEnvironmentVariable("TEST_KAFKA_BOOTSTRAP_SERVERS")!;
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrapServers }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification { Name = topic, NumPartitions = 1, ReplicationFactor = 1 }]);
        try
        {
            await using var context = database.CreateContext();
            var sprint = new SprintEntity
            {
                Name = "Listener sprint", ProjectId = 1, State = SprintState.Active,
                StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 14)
            };
            context.Sprints.Add(sprint);
            await context.SaveChangesAsync();
            context.Stories.AddRange(Enum.GetValues<StoryStatus>().Select(status => new StoryEntity
            {
                Name = $"Listener {status}", Description = "Preserve details", StoryPoints = 8,
                ProjectId = 1, SprintId = sprint.Id, Status = status
            }));
            context.Stories.Add(new StoryEntity
            {
                Name = "Unassigned", Description = "", ProjectId = 1, Status = StoryStatus.Test
            });
            await context.SaveChangesAsync();
            var before = await context.Stories.AsNoTracking().OrderBy(story => story.Id).ToArrayAsync();
            var message = new SprintStateChangedEvent(Guid.NewGuid(), sprint.Id, 1,
                activated ? SprintState.New : SprintState.Active,
                activated ? SprintState.Active : SprintState.Closed, DateTimeOffset.UtcNow);
            var expectedStatus = activated ? StoryStatus.Ready : StoryStatus.Closed;
            using var producer = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = bootstrapServers }).Build();
            await producer.ProduceAsync(topic, new Message<string, string>
            {
                Key = sprint.Id.ToString(), Value = JsonSerializer.Serialize(message, JsonSerializerOptions.Web)
            });
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            using var offsets = new ConsumerBuilder<string, string>(new ConsumerConfig
            {
                BootstrapServers = bootstrapServers, GroupId = group, EnableAutoCommit = false
            }).Build();
            var partition = new TopicPartition(topic, 0);
            await using (var failedServices = CreateListenerServices(database, bootstrapServers, topic, group, new FailingStoryUpdateInterceptor()))
            {
                var listener = failedServices.GetServices<IHostedService>().OfType<BackgroundService>().Single();
                await listener.StartAsync(timeout.Token);
                await Assert.ThrowsAsync<InvalidOperationException>(() => listener.ExecuteTask!.WaitAsync(timeout.Token));
                Assert.Equal(Offset.Unset, offsets.Committed([partition], TimeSpan.FromSeconds(10)).Single().Offset);
                Assert.Equal(before.Select(story => story.Status),
                    await context.Stories.AsNoTracking().OrderBy(story => story.Id).Select(story => story.Status).ToArrayAsync());
            }
            await using (var services = CreateListenerServices(database, bootstrapServers, topic, group))
            {
                var listener = services.GetServices<IHostedService>().OfType<BackgroundService>().Single();
                await listener.StartAsync(timeout.Token);
                try
                {
                    await producer.ProduceAsync(topic, new Message<string, string>
                    {
                        Key = sprint.Id.ToString(), Value = JsonSerializer.Serialize(message, JsonSerializerOptions.Web)
                    });
                    while (offsets.Committed([partition], TimeSpan.FromSeconds(10)).Single().Offset != new Offset(2))
                    {
                        await Task.Delay(100, timeout.Token);
                    }
                    var after = await context.Stories.AsNoTracking().OrderBy(story => story.Id).ToArrayAsync(timeout.Token);
                    Assert.Equal(before.Length, after.Length);
                    for (var index = 0; index < before.Length; index++)
                    {
                        var expected = before[index];
                        var actual = after[index];
                        Assert.Equal(expected.ProjectId == 1 && expected.SprintId == sprint.Id ? expectedStatus : expected.Status, actual.Status);
                        Assert.Equal((expected.Id, expected.Name, expected.Description, expected.ProjectId, expected.SprintId, expected.StoryPoints),
                            (actual.Id, actual.Name, actual.Description, actual.ProjectId, actual.SprintId, actual.StoryPoints));
                    }
                    Assert.Equal(SprintState.Active, await context.Sprints.AsNoTracking()
                        .Where(item => item.Id == sprint.Id).Select(item => item.State).SingleAsync(timeout.Token));
                    var storyId = before.First(story => story.SprintId == sprint.Id).Id;
                    await context.Stories.Where(story => story.Id == storyId)
                        .ExecuteUpdateAsync(setters => setters.SetProperty(story => story.Status, StoryStatus.Completed), timeout.Token);
                    var wrongProjectMessage = message with { EventId = Guid.NewGuid(), ProjectId = 2 };
                    await producer.ProduceAsync(topic, new Message<string, string>
                    {
                        Key = sprint.Id.ToString(),
                        Value = JsonSerializer.Serialize(wrongProjectMessage, JsonSerializerOptions.Web)
                    }, timeout.Token);
                    while (offsets.Committed([partition], TimeSpan.FromSeconds(10)).Single().Offset != new Offset(3))
                    {
                        await Task.Delay(100, timeout.Token);
                    }
                    Assert.Equal(StoryStatus.Completed, await context.Stories.AsNoTracking()
                        .Where(story => story.Id == storyId).Select(story => story.Status).SingleAsync(timeout.Token));
                }
                finally
                {
                    await listener.StopAsync(CancellationToken.None);
                }
            }
        }
        finally
        {
            await admin.DeleteTopicsAsync([topic]);
        }
    }

    [SprintClosedInfrastructureFact]
    public async Task ConsumerRejectsWrongEventTypeWithoutCommitting()
    {
        await using var database = await TestDatabase.CreateAsync();
        var topic = "sprint-state-changed-invalid-" + Guid.NewGuid().ToString("N");
        var group = Guid.NewGuid().ToString("N");
        var bootstrapServers = Environment.GetEnvironmentVariable("TEST_KAFKA_BOOTSTRAP_SERVERS")!;
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrapServers }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification { Name = topic, NumPartitions = 1, ReplicationFactor = 1 }]);
        try
        {
            await using var context = database.CreateContext();
            var storyId = await context.Stories.Where(story => story.SprintId == 1)
                .Select(story => story.Id).FirstAsync();
            await context.Stories.Where(story => story.Id == storyId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(story => story.Status, StoryStatus.Completed));
            using var producer = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = bootstrapServers }).Build();
            await producer.ProduceAsync(topic, new Message<string, string>
            {
                Key = "1", Value = JsonSerializer.Serialize(new
                {
                    eventId = Guid.NewGuid(), sprintId = 1, projectId = 2,
                    lastState = "Active", newState = "Closed", timestamp = DateTimeOffset.UtcNow, eventType = "OtherEvent"
                })
            });
            await using var services = CreateListenerServices(database, bootstrapServers, topic, group);
            var listener = services.GetServices<IHostedService>().OfType<KafkaSprintStateChangedConsumer>().Single();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await listener.StartAsync(timeout.Token);
            await Assert.ThrowsAsync<JsonException>(() => listener.ExecuteTask!.WaitAsync(timeout.Token));
            using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
            {
                BootstrapServers = bootstrapServers, GroupId = group, EnableAutoCommit = false
            }).Build();
            Assert.Equal(Offset.Unset, consumer.Committed([new TopicPartition(topic, 0)], TimeSpan.FromSeconds(10)).Single().Offset);
            Assert.Equal(StoryStatus.Completed, await context.Stories.AsNoTracking()
                .Where(story => story.Id == storyId).Select(story => story.Status).SingleAsync());
        }
        finally
        {
            await admin.DeleteTopicsAsync([topic]);
        }
    }

    [SprintClosedInfrastructureFact]
    public async Task ActivateApiPublishesEventAndReadiesOnlySprintStories()
    {
        await using var database = await TestDatabase.CreateAsync();
        var topic = "sprint-state-changed-test-" + Guid.NewGuid().ToString("N");
        var bootstrapServers = Environment.GetEnvironmentVariable("TEST_KAFKA_BOOTSTRAP_SERVERS")!;
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrapServers }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification { Name = topic, NumPartitions = 1, ReplicationFactor = 1 }]);
        try
        {
            await using var context = database.CreateContext();
            var sprint = new SprintEntity
            {
                Name = "Activation sprint", ProjectId = 1, State = SprintState.New,
                StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 14)
            };
            var other = new SprintEntity
            {
                Name = "Other sprint", ProjectId = 1, State = SprintState.New,
                StartDate = sprint.StartDate, EndDate = sprint.EndDate
            };
            context.Sprints.AddRange(sprint, other);
            await context.SaveChangesAsync();
            context.Stories.AddRange(Enum.GetValues<StoryStatus>().Select(status => new StoryEntity
            {
                Name = $"Activation {status}", Description = "Preserve details", ProjectId = 1,
                SprintId = sprint.Id, Status = status, StoryPoints = 8
            }));
            context.Stories.AddRange(
                new StoryEntity { Name = "Other sprint story", Description = "", ProjectId = 1, SprintId = other.Id, Status = StoryStatus.Development },
                new StoryEntity { Name = "Unassigned story", Description = "", ProjectId = 1, Status = StoryStatus.Test });
            await context.SaveChangesAsync();
            var before = await context.Stories.AsNoTracking().OrderBy(story => story.Id).ToArrayAsync();
            await using var app = CreateSprintApplication(database, bootstrapServers, topic);
            await app.StartAsync();
            using var client = app.GetTestClient();
            client.Authenticate();
            using var response = await client.PatchAsync($"/api/v1/projects/DFPRJ/sprints/{sprint.Id}/activate", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Active", (await response.Content.ReadFromJsonAsync<Sprint>())!.State);
            using var rejected = await client.PatchAsync($"/api/v1/projects/DFPRJ/sprints/{other.Id}/activate", null);
            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);

            using var observer = new ConsumerBuilder<string, string>(new ConsumerConfig
            {
                BootstrapServers = bootstrapServers, GroupId = Guid.NewGuid().ToString("N"),
                AutoOffsetReset = AutoOffsetReset.Earliest, EnableAutoCommit = false
            }).Build();
            observer.Subscribe(topic);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            var delivered = observer.Consume(timeout.Token);
            var message = JsonSerializer.Deserialize<SprintStateChangedEvent>(delivered.Message.Value, JsonSerializerOptions.Web)!;
            Assert.Equal(sprint.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), delivered.Message.Key);
            Assert.Equal((1, sprint.Id), (message.ProjectId, message.SprintId));
            Assert.NotEqual(Guid.Empty, message.EventId);
            Assert.NotEqual(default, message.Timestamp);
            Assert.Equal((SprintState.New, SprintState.Active), (message.LastState, message.NewState));
            using var json = JsonDocument.Parse(delivered.Message.Value);
            Assert.Equal("SprintStateChangedEvent", json.RootElement.GetProperty("eventType").GetString());
            Assert.Equal("New", json.RootElement.GetProperty("lastState").GetString());
            Assert.Equal("Active", json.RootElement.GetProperty("newState").GetString());
            using var producer = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = bootstrapServers }).Build();
            await producer.ProduceAsync(topic, new Message<string, string> { Key = delivered.Message.Key, Value = delivered.Message.Value }, timeout.Token);
            using var offsets = new ConsumerBuilder<string, string>(new ConsumerConfig
            {
                BootstrapServers = bootstrapServers, GroupId = app.Configuration["Kafka:SprintStateChangedConsumerGroup"],
                EnableAutoCommit = false
            }).Build();
            var partition = new TopicPartition(topic, 0);
            while (offsets.Committed([partition], TimeSpan.FromSeconds(10)).Single().Offset != new Offset(2))
                await Task.Delay(100, timeout.Token);
            var after = await context.Stories.AsNoTracking().OrderBy(story => story.Id).ToArrayAsync(timeout.Token);
            Assert.Equal(before.Length, after.Length);
            for (var index = 0; index < before.Length; index++)
            {
                var expected = before[index];
                var actual = after[index];
                Assert.Equal(expected.ProjectId == 1 && expected.SprintId == sprint.Id ? StoryStatus.Ready : expected.Status, actual.Status);
                Assert.Equal((expected.Id, expected.Name, expected.Description, expected.ProjectId, expected.SprintId, expected.StoryPoints),
                    (actual.Id, actual.Name, actual.Description, actual.ProjectId, actual.SprintId, actual.StoryPoints));
            }
            var storyId = before.First(story => story.SprintId == sprint.Id).Id;
            await context.Stories.Where(story => story.Id == storyId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(story => story.Status, StoryStatus.Development), timeout.Token);
            await producer.ProduceAsync(topic, new Message<string, string>
            {
                Key = delivered.Message.Key,
                Value = JsonSerializer.Serialize(message with { ProjectId = 2, EventId = Guid.NewGuid() }, JsonSerializerOptions.Web)
            }, timeout.Token);
            while (offsets.Committed([partition], TimeSpan.FromSeconds(10)).Single().Offset != new Offset(3))
                await Task.Delay(100, timeout.Token);
            Assert.Equal(StoryStatus.Development, await context.Stories.AsNoTracking()
                .Where(story => story.Id == storyId).Select(story => story.Status).SingleAsync(timeout.Token));
            Assert.Equal(SprintState.Active, await context.Sprints.AsNoTracking()
                .Where(item => item.Id == sprint.Id).Select(item => item.State).SingleAsync(timeout.Token));
            Assert.Equal(3, observer.QueryWatermarkOffsets(partition, TimeSpan.FromSeconds(10)).High.Value);
            string[] metricLines;
            do
            {
                metricLines = (await client.GetStringAsync("/metrics", timeout.Token)).Split('\n')
                    .Select(line => line.TrimEnd('\r')).ToArray();
                if (metricLines.Any(line => line.StartsWith("kafka_consumer_messages_total{", StringComparison.Ordinal)
                    && line.Contains($"kafka_topic=\"{topic}\"", StringComparison.Ordinal) && line.EndsWith("} 3", StringComparison.Ordinal))
                    && metricLines.Any(line => line.StartsWith("kafka_consumer_process_duration_seconds_count{", StringComparison.Ordinal)
                        && line.Contains($"kafka_topic=\"{topic}\"", StringComparison.Ordinal) && line.EndsWith("} 3", StringComparison.Ordinal)))
                    break;
                await Task.Delay(100, timeout.Token);
            } while (true);
            MetricAssertions.HasValue(metricLines, "kafka_producer_messages_total", "1",
                $"kafka_topic=\"{topic}\"", "event_type=\"SprintStateChangedEvent\"", "outcome=\"success\"");
            MetricAssertions.HasValue(metricLines, "kafka_producer_publish_duration_seconds_count", "1", $"kafka_topic=\"{topic}\"");
            MetricAssertions.HasValue(metricLines, "kafka_consumer_messages_total", "3",
                $"kafka_topic=\"{topic}\"", "event_type=\"SprintStateChangedEvent\"", "outcome=\"success\"");
            MetricAssertions.HasValue(metricLines, "kafka_consumer_process_duration_seconds_count", "3", $"kafka_topic=\"{topic}\"");
            MetricAssertions.HasValue(metricLines, "kafka_consumer_stories_updated_total",
                Enum.GetValues<StoryStatus>().Count(status => status != StoryStatus.Ready).ToString(System.Globalization.CultureInfo.InvariantCulture),
                $"kafka_topic=\"{topic}\"");
            observer.Close();
            await app.StopAsync();
        }
        finally
        {
            await admin.DeleteTopicsAsync([topic]);
        }
    }

    [SprintClosedInfrastructureFact]
    public async Task ConcurrentActivationsEnforceActiveLimitAndPublishingFailureRollsBack()
    {
        await using var database = await TestDatabase.CreateAsync();
        var topic = "sprint-state-changed-race-" + Guid.NewGuid().ToString("N");
        var bootstrapServers = Environment.GetEnvironmentVariable("TEST_KAFKA_BOOTSTRAP_SERVERS")!;
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrapServers }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification { Name = topic, NumPartitions = 1, ReplicationFactor = 1 }]);
        try
        {
            await using var context = database.CreateContext();
            var sprints = new[] { "First activation", "Second activation" }.Select(name => new SprintEntity
            {
                Name = name, ProjectId = 1, State = SprintState.New,
                StartDate = new DateOnly(2026, 12, 1), EndDate = new DateOnly(2026, 12, 14)
            }).ToArray();
            context.Sprints.AddRange(sprints);
            await context.SaveChangesAsync();
            await using (var services = CreateListenerServices(database, bootstrapServers, topic, Guid.NewGuid().ToString("N")))
            {
                await using var scope = services.CreateAsyncScope();
                var service = new SprintService(scope.ServiceProvider.GetRequiredService<ISprintRepository>(),
                    scope.ServiceProvider.GetRequiredService<IProjectService>(), scope.ServiceProvider.GetRequiredService<IStoryRepository>(),
                    new TestSprintStateChangedPublisher
                    {
                        BeforePublish = _ => throw new KafkaException(new Error(ErrorCode.Local_MsgTimedOut))
                    }, NullLogger<SprintService>.Instance);
                await Assert.ThrowsAsync<KafkaException>(() =>
                    service.ActivateAsync("DFPRJ", sprints[0].Id, CancellationToken.None));
                Assert.Equal(0, await context.Sprints.CountAsync(item => item.ProjectId == 1 && item.State == SprintState.Active));
            }
            await using var app = CreateSprintApplication(database, bootstrapServers, topic);
            await app.StartAsync();
            using var client = app.GetTestClient();
            client.Authenticate();
            var responses = await Task.WhenAll(sprints.Select(sprint =>
                client.PatchAsync($"/api/v1/projects/DFPRJ/sprints/{sprint.Id}/activate", null)));
            try
            {
                Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
                var rejectedResponse = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.OK);
                Assert.Contains(rejectedResponse.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.InternalServerError });
                Assert.Equal(1, await context.Sprints.CountAsync(item => item.ProjectId == 1 && item.State == SprintState.Active));
                var loserId = await context.Sprints.AsNoTracking()
                    .Where(item => item.ProjectId == 1 && item.State == SprintState.New).Select(item => item.Id).SingleAsync();
                var exception = await Assert.ThrowsAsync<PostgresException>(() => context.Sprints.Where(item => item.Id == loserId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.State, SprintState.Active)));
                Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
                Assert.Equal(CatalogDbContext.SprintActiveUniqueIndex, exception.ConstraintName);
                using var observer = new ConsumerBuilder<string, string>(new ConsumerConfig
                {
                    BootstrapServers = bootstrapServers, GroupId = Guid.NewGuid().ToString("N"), EnableAutoCommit = false
                }).Build();
                var expectedEvents = rejectedResponse.StatusCode == HttpStatusCode.Conflict ? 1 : 2;
                Assert.Equal(expectedEvents, observer.QueryWatermarkOffsets(new TopicPartition(topic, 0), TimeSpan.FromSeconds(10)).High.Value);
            }
            finally
            {
                foreach (var response in responses)
                    response.Dispose();
            }
            await app.StopAsync();
        }
        finally
        {
            await admin.DeleteTopicsAsync([topic]);
        }
    }

    [SprintClosedInfrastructureFact]
    public async Task CloseApiPublishesEventAndSavesClosedState()
    {
        await using var database = await TestDatabase.CreateAsync();
        var topic = "sprint-state-changed-test-" + Guid.NewGuid().ToString("N");
        var bootstrapServers = Environment.GetEnvironmentVariable("TEST_KAFKA_BOOTSTRAP_SERVERS")!;
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrapServers }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification { Name = topic, NumPartitions = 1, ReplicationFactor = 1 }]);
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Kafka:BootstrapServers"] = bootstrapServers,
                ["Kafka:SprintStateChangedTopic"] = topic,
                ["Kafka:SprintStateChangedConsumerGroup"] = Guid.NewGuid().ToString("N")
            });
            builder.Services.AddApiValidation();
            builder.Services.AddProblemDetails();
            builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
            builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
            builder.Services.AddTestAuthentication();
            builder.Services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
            builder.Services.AddBusinessServices(database.ConnectionString);
            builder.Services.AddSprintStateChangedPublishing(builder.Configuration);
            builder.Services.AddSprintStateChangedListening();
            await using var app = builder.Build();
            app.UseExceptionHandler();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapGroup("/api/v1").MapSprints();
            await app.StartAsync();
            using var client = app.GetTestClient();
            client.Authenticate();

            using var created = await client.PostAsJsonAsync("/api/v1/projects/DFPRJ/sprints",
                new { name = "Integration sprint", startDate = "2026-12-01", endDate = "2026-12-14" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var sprint = (await created.Content.ReadFromJsonAsync<Sprint>())!;
            var path = $"/api/v1/projects/DFPRJ/sprints/{sprint.Id}";
            using var activated = await client.PatchAsync(path + "/activate", null);
            Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            using var offsets = new ConsumerBuilder<string, string>(new ConsumerConfig
            {
                BootstrapServers = bootstrapServers, GroupId = app.Configuration["Kafka:SprintStateChangedConsumerGroup"],
                EnableAutoCommit = false
            }).Build();
            var partition = new TopicPartition(topic, 0);
            while (offsets.Committed([partition], TimeSpan.FromSeconds(10)).Single().Offset != new Offset(1))
                await Task.Delay(100, timeout.Token);
            await using (var setup = database.CreateContext())
            {
                setup.Stories.Add(new StoryEntity
                {
                    Name = "Assigned story", Description = "", ProjectId = 1,
                    SprintId = sprint.Id, Status = StoryStatus.Development
                });
                await setup.SaveChangesAsync();
                using var rejected = await client.PatchAsync(path + "/close", null);
                Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
                Assert.Equal(SprintState.Active, await setup.Sprints.AsNoTracking()
                    .Where(item => item.Id == sprint.Id).Select(item => item.State).SingleAsync());
                await setup.Stories.Where(story => story.SprintId == sprint.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(story => story.Status, StoryStatus.Completed));
            }
            using var closed = await client.PatchAsync(path + "/close", null);
            Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
            using var duplicate = await client.PatchAsync(path + "/close", null);
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

            using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
            {
                BootstrapServers = bootstrapServers,
                GroupId = Guid.NewGuid().ToString("N"),
                AutoOffsetReset = AutoOffsetReset.Earliest,
                EnableAutoCommit = false
            }).Build();
            consumer.Subscribe(topic);
            var activation = JsonSerializer.Deserialize<SprintStateChangedEvent>(
                consumer.Consume(timeout.Token).Message.Value, JsonSerializerOptions.Web)!;
            Assert.Equal((SprintState.New, SprintState.Active), (activation.LastState, activation.NewState));
            var delivered = consumer.Consume(timeout.Token);
            var message = JsonSerializer.Deserialize<SprintStateChangedEvent>(
                delivered.Message.Value, JsonSerializerOptions.Web)!;
            Assert.Equal(sprint.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), delivered.Message.Key);
            using var json = JsonDocument.Parse(delivered.Message.Value);
            Assert.Equal("SprintStateChangedEvent", json.RootElement.GetProperty("eventType").GetString());
            Assert.Equal("Active", json.RootElement.GetProperty("lastState").GetString());
            Assert.Equal("Closed", json.RootElement.GetProperty("newState").GetString());
            Assert.Equal(sprint.Id, message.SprintId);
            Assert.Equal(1, message.ProjectId);
            Assert.NotEqual(Guid.Empty, message.EventId);
            Assert.Equal((SprintState.Active, SprintState.Closed), (message.LastState, message.NewState));
            Assert.NotEqual(default, message.Timestamp);
            Assert.Equal(2, consumer.QueryWatermarkOffsets(partition, TimeSpan.FromSeconds(10)).High.Value);

            await using var context = database.CreateContext();
            Assert.Equal(SprintState.Closed, await context.Sprints
                .Where(item => item.Id == sprint.Id).Select(item => item.State).SingleAsync(timeout.Token));
            while (await context.Stories.AsNoTracking().AnyAsync(
                story => story.ProjectId == 1 && story.SprintId == sprint.Id && story.Status != StoryStatus.Closed, timeout.Token))
            {
                await Task.Delay(100, timeout.Token);
            }
            Assert.Equal(1, await context.Stories.CountAsync(story => story.ProjectId == 1
                && story.SprintId == sprint.Id && story.Status == StoryStatus.Closed, timeout.Token));
            await app.StopAsync();
            consumer.Close();
        }
        finally
        {
            await admin.DeleteTopicsAsync([topic]);
        }
    }

    private static WebApplication CreateSprintApplication(
        TestDatabase database, string bootstrapServers, string topic)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Kafka:BootstrapServers"] = bootstrapServers,
            ["Kafka:SprintStateChangedTopic"] = topic,
            ["Kafka:SprintStateChangedConsumerGroup"] = Guid.NewGuid().ToString("N")
        });
        builder.Services.AddApiValidation();
        builder.Services.AddApiMetrics(builder.Configuration);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<NotFoundExceptionHandler>();
        builder.Services.AddExceptionHandler<ConflictExceptionHandler>();
        builder.Services.AddTestAuthentication();
        builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddBusinessServices(database.ConnectionString);
        builder.Services.AddSprintStateChangedPublishing(builder.Configuration);
        builder.Services.AddSprintStateChangedListening();
        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseRouting();
        app.UseApiMetrics();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapApiMetrics();
        app.MapGroup("/api/v1").MapSprints();
        return app;
    }

    private static ServiceProvider CreateListenerServices(
        TestDatabase database, string bootstrapServers, string topic, string group, DbCommandInterceptor? interceptor = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Kafka:BootstrapServers"] = bootstrapServers,
            ["Kafka:SprintStateChangedTopic"] = topic,
            ["Kafka:SprintStateChangedConsumerGroup"] = group
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBusinessServices(database.ConnectionString);
        services.AddSprintStateChangedPublishing(configuration);
        services.AddSprintStateChangedListening();
        if (interceptor is not null)
        {
            services.AddDbContext<CatalogDbContext>(options => options.AddInterceptors(interceptor));
        }
        return services.BuildServiceProvider();
    }

    private sealed class FailingStoryUpdateInterceptor : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated story update failure.");
    }

    private sealed class TestDatabase(string adminConnectionString, string name, string connectionString) : IAsyncDisposable
    {
        public string ConnectionString => connectionString;
        public CatalogDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(ConnectionString).Options);

        public static async Task<TestDatabase> CreateAsync()
        {
            var adminConnectionString = Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION_STRING")!;
            var name = "sprint_closed_test_" + Guid.NewGuid().ToString("N");
            await using var admin = new NpgsqlConnection(adminConnectionString);
            await admin.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin);
            await command.ExecuteNonQueryAsync();
            var connectionString = new NpgsqlConnectionStringBuilder(adminConnectionString) { Database = name }.ConnectionString;
            var database = new TestDatabase(adminConnectionString, name, connectionString);
            var initialized = false;
            try
            {
                await using var context = database.CreateContext();
                await context.Database.MigrateAsync();
                initialized = true;
                return database;
            }
            finally
            {
                if (!initialized)
                {
                    await database.DisposeAsync();
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            await using var admin = new NpgsqlConnection(adminConnectionString);
            await admin.OpenAsync();
            await using var command = new NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", admin);
            await command.ExecuteNonQueryAsync();
        }
    }
}

internal sealed class SprintClosedInfrastructureFactAttribute : FactAttribute
{
    public SprintClosedInfrastructureFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION_STRING"))
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TEST_KAFKA_BOOTSTRAP_SERVERS")))
        {
            Skip = "Set TEST_POSTGRES_CONNECTION_STRING and TEST_KAFKA_BOOTSTRAP_SERVERS to run isolated infrastructure tests.";
        }
    }
}