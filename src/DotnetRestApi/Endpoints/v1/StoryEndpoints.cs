using Microsoft.AspNetCore.Http.HttpResults;
using org.company.api.Endpoints.v1.Models;
using org.company.business.Services;
using BusinessStory = org.company.business.Models.Story;

namespace org.company.api.Endpoints.v1;

public static class StoryEndpoints
{
    public static void MapStories(this RouteGroupBuilder app)
    {
        var endpoints = app.MapGroup("/stories").WithTags("Stories");
        const string getByIdRoute = "GetStoryByIdV1";

        endpoints.MapGet("/", async (IStoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken)).Select(ToResponse).ToArray()))
            .WithMetadata(new WorkItemEndpointMetadata(WorkItemResource.Story, "v1", "list"))
            .WithName("GetStoriesV1")
            .WithSummary("Get all stories.")
            .Produces<Story[]>(StatusCodes.Status200OK);

        endpoints.MapGet("/{id:int}", async (int id, IStoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.GetByIdAsync(id, cancellationToken))))
            .WithMetadata(new WorkItemEndpointMetadata(WorkItemResource.Story, "v1", "get"))
            .WithName(getByIdRoute)
            .WithSummary("Get a story by ID.")
            .Produces<Story>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost("/", async Task<CreatedAtRoute<Story>> (
            StoryRequest request, IStoryService service, CancellationToken cancellationToken) =>
        {
            var story = await service.CreateAsync(request.Name, request.Description, request.Status,
                request.ProjectId, request.SprintId, request.StoryPoints, cancellationToken);
            return TypedResults.CreatedAtRoute(ToResponse(story), getByIdRoute, new { id = story.Id });
        })
            .WithMetadata(new WorkItemEndpointMetadata(WorkItemResource.Story, "v1", "create"))
            .WithName("CreateStoryV1")
            .WithSummary("Create a story.")
            .WithDescription("The optional sprint must belong to the project. Status defaults to New.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPut("/{id:int}", async (
            int id, StoryRequest request, IStoryService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateAsync(id, request.Name, request.Description, request.Status,
                request.ProjectId, request.SprintId, request.StoryPoints, cancellationToken))))
            .WithMetadata(new WorkItemEndpointMetadata(WorkItemResource.Story, "v1", "update"))
            .WithName("UpdateStoryV1")
            .WithSummary("Replace a story.")
            .WithDescription("The optional sprint must belong to the project. Status defaults to New.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapDelete("/{id:int}", async (int id, IStoryService service, CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return TypedResults.NoContent();
        })
            .WithMetadata(new WorkItemEndpointMetadata(WorkItemResource.Story, "v1", "delete"))
            .WithName("DeleteStoryV1")
            .WithSummary("Delete a story.")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static Story ToResponse(BusinessStory story) =>
        new(story.Id, story.Name, story.Description, story.Status, story.ProjectId, story.SprintId, story.StoryPoints);
}
