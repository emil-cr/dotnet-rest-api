using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using org.company.api.Endpoints.v1.Models;
using org.company.business.Services;
using BusinessStory = org.company.business.Models.Story;

namespace org.company.api.Endpoints.v1;

public static class StoryEndpoints
{
    public static void MapStories(this RouteGroupBuilder app)
    {
        var endpoints = app.MapGroup("/projects/{project-key}/stories").WithTags("Stories");
        const string getByIdRoute = "GetStoryByIdV1";

        app.MapGet("/projects/{project-key}/sprints/{sprint-id:int}/stories", async (
            [FromRoute(Name = "project-key")] string projectKey, [FromRoute(Name = "sprint-id")] int sprintId, IStoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetBySprintAsync(projectKey, sprintId, cancellationToken)).Select(ToResponse).ToArray()))
            .WithMetadata(new StoryEndpointMetadata("v1", "list_by_sprint"))
            .WithTags("Stories")
            .WithName("GetSprintStoriesV1")
            .WithSummary("Get all stories for a sprint.")
            .WithDescription("Returns stories ordered by ID, or an empty list for a sprint with no stories. The sprint must belong to the project.")
            .Produces<Story[]>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapGet("/", async ([FromRoute(Name = "project-key")] string projectKey, IStoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(projectKey, cancellationToken)).Select(ToResponse).ToArray()))
            .WithMetadata(new StoryEndpointMetadata("v1", "list"))
            .WithName("GetStoriesV1")
            .WithSummary("Get all stories for a project.")
            .Produces<Story[]>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapGet("/{id:int}", async ([FromRoute(Name = "project-key")] string projectKey, int id, IStoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.GetByIdAsync(projectKey, id, cancellationToken))))
            .WithMetadata(new StoryEndpointMetadata("v1", "get"))
            .WithName(getByIdRoute)
            .WithSummary("Get a story by ID.")
            .Produces<Story>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost("/", async Task<Results<CreatedAtRoute<Story>, ValidationProblem>> (
            [FromRoute(Name = "project-key")] string projectKey, StoryRequest request, IStoryService service, CancellationToken cancellationToken) =>
        {
            if (!TryPrefixName(projectKey, request.Name, out var name))
            {
                return NameTooLong();
            }
            var story = await service.CreateAsync(projectKey, name, request.Description, request.StoryPoints, cancellationToken);
            return TypedResults.CreatedAtRoute(ToResponse(story), getByIdRoute,
                new RouteValueDictionary { ["project-key"] = projectKey, ["id"] = story.Id });
        })
            .WithMetadata(new StoryEndpointMetadata("v1", "create"))
            .WithName("CreateStoryV1")
            .WithSummary("Create a story.")
            .WithDescription("The project key is prefixed to the name. New stories have status New and no sprint.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPut("/{id:int}", async Task<Results<Ok<Story>, ValidationProblem>> (
            [FromRoute(Name = "project-key")] string projectKey, int id, StoryRequest request, IStoryService service, CancellationToken cancellationToken) =>
        {
            if (!TryPrefixName(projectKey, request.Name, out var name))
            {
                return NameTooLong();
            }
            return TypedResults.Ok(ToResponse(await service.UpdateAsync(projectKey, id, name, request.Description,
                request.StoryPoints, cancellationToken)));
        })
            .WithMetadata(new StoryEndpointMetadata("v1", "update"))
            .WithName("UpdateStoryV1")
            .WithSummary("Replace a story.")
            .WithDescription("Replaces the name, description, and story points. The project, sprint, and status cannot be changed.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPatch("/{id:int}/status", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, StoryStatusRequest request, IStoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateStatusAsync(projectKey, id, request.Status, cancellationToken))))
            .WithMetadata(new StoryEndpointMetadata("v1", "update"))
            .WithName("UpdateStoryStatusV1")
            .WithSummary("Change a story's status.")
            .WithDescription("Allowed transitions: New to In preparation, In preparation to Ready, Ready to Development, Development to Test, and Test to Completed.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPatch("/{id:int}/sprint", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, StorySprintRequest request, IStoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateSprintAsync(projectKey, id, request.SprintId, cancellationToken))))
            .WithMetadata(new StoryEndpointMetadata("v1", "update"))
            .WithName("UpdateStorySprintV1")
            .WithSummary("Assign or unassign a story's sprint.")
            .WithDescription("The sprint must belong to the project and not be closed. Unassign before moving to another sprint.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapDelete("/{id:int}", async ([FromRoute(Name = "project-key")] string projectKey, int id, IStoryService service, CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(projectKey, id, cancellationToken);
            return TypedResults.NoContent();
        })
            .WithMetadata(new StoryEndpointMetadata("v1", "delete"))
            .WithName("DeleteStoryV1")
            .WithSummary("Delete a story.")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static Story ToResponse(BusinessStory story) =>
        new(story.Id, story.Name, story.Description, story.Status, story.ProjectId, story.SprintId, story.StoryPoints);

    private static bool TryPrefixName(string projectKey, string name, out string prefixedName)
    {
        var prefix = $"{projectKey}: ";
        prefixedName = name.StartsWith(prefix, StringComparison.Ordinal) ? name : prefix + name;
        return prefixedName.Length <= 200;
    }

    private static ValidationProblem NameTooLong() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["name"] = ["The story name must be at most 200 characters including the project key prefix."]
        });
}
