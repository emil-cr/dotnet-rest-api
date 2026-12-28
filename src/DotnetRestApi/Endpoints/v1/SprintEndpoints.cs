using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using org.company.api.Endpoints.v1.Models;
using org.company.business.Services;
using BusinessSprint = org.company.business.Models.Sprint;

namespace org.company.api.Endpoints.v1;

public static class SprintEndpoints
{
    public static void MapSprints(this RouteGroupBuilder app)
    {
        var endpoints = app.MapGroup("/projects/{project-key}/sprints").WithTags("Sprints");
        const string getByIdRoute = "GetSprintByIdV1";

        endpoints.MapGet("/", async (
            [FromRoute(Name = "project-key")] string projectKey, HttpContext context, ISprintService service, CancellationToken cancellationToken) =>
        {
            var (projectId, sprints) = await service.GetByProjectKeyAsync(projectKey, cancellationToken);
            context.Items[MetricsConfiguration.ProjectIdItemKey] = projectId;
            return TypedResults.Ok(sprints.Select(ToResponse).ToArray());
        })
            .WithMetadata(new SprintEndpointMetadata("v1", "list_by_project", IncludeProjectId: true))
            .WithTags("Sprints")
            .WithName("GetProjectSprintsV1")
            .WithSummary("Get all sprints for a project.")
            .WithDescription("Returns an empty list if the project has no sprints.")
            .Produces<Sprint[]>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapGet("/{id:int}", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.GetByIdAsync(projectKey, id, cancellationToken))))
            .WithMetadata(new SprintEndpointMetadata("v1", "get"))
            .WithName(getByIdRoute)
            .WithSummary("Get a sprint by ID.")
            .Produces<Sprint>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost("/", async Task<CreatedAtRoute<Sprint>> (
            [FromRoute(Name = "project-key")] string projectKey, SprintRequest request, ISprintService service, CancellationToken cancellationToken) =>
        {
            var sprint = await service.CreateAsync(projectKey, request.Name, request.StartDate, request.EndDate, cancellationToken);
            return TypedResults.CreatedAtRoute(ToResponse(sprint), getByIdRoute,
                new RouteValueDictionary { ["project-key"] = projectKey, ["id"] = sprint.Id });
        })
            .WithMetadata(new SprintEndpointMetadata("v1", "create"))
            .WithName("CreateSprintV1")
            .WithSummary("Create a sprint.")
            .WithDescription("Requires an existing project. Names are unique case-insensitively within a project. New sprints have state New.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPut("/{id:int}", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, SprintRequest request, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateAsync(
                projectKey, id, request.Name, request.StartDate, request.EndDate, cancellationToken))))
            .WithMetadata(new SprintEndpointMetadata("v1", "update"))
            .WithName("UpdateSprintV1")
            .WithSummary("Update a sprint.")
            .WithDescription("Replaces the sprint's name and dates. The project and state cannot be changed.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPatch("/{id:int}/state", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, SprintStateRequest request, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateStateAsync(projectKey, id, request.State, cancellationToken))))
            .WithMetadata(new SprintEndpointMetadata("v1", "update"))
            .WithName("UpdateSprintStateV1")
            .WithSummary("Change a sprint's state.")
            .WithDescription("Allowed transitions: New to Active, and Active to Closed. Activation requires no Active sprint in the project. Both transitions publish their Kafka event before saving; closing requires all sprint stories to be Completed.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPost("/{id:int}/activate", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.ActivateAsync(projectKey, id, cancellationToken))))
            .WithMetadata(new SprintEndpointMetadata("v1", "activate"))
            .WithName("ActivateSprintV1")
            .WithSummary("Activate a new sprint.")
            .WithDescription("Only a New sprint can be activated, and the project must have no Active sprint. Publishes SprintActivatedEvent to Kafka before saving the state.")
            .Produces<Sprint>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPatch("/{id:int}/activate", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.ActivateAsync(projectKey, id, cancellationToken))))
            .WithMetadata(new SprintEndpointMetadata("v1", "activate"))
            .WithName("ActivateSprintByPatchV1")
            .WithSummary("Activate a new sprint.")
            .WithDescription("Only a New sprint can be activated, and the project must have no Active sprint. Publishes SprintActivatedEvent to Kafka before saving the state.")
            .Produces<Sprint>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPost("/{id:int}/close", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.CloseAsync(projectKey, id, cancellationToken))))
            .WithMetadata(new SprintEndpointMetadata("v1", "close"))
            .WithName("CloseSprintV1")
            .WithSummary("Close an active sprint.")
            .WithDescription("Only an Active sprint with all its stories Completed can be closed. Publishes SprintClosedEvent to Kafka before saving the state.")
            .Produces<Sprint>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPatch("/{id:int}/close", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.CloseAsync(projectKey, id, cancellationToken))))
            .WithMetadata(new SprintEndpointMetadata("v1", "close"))
            .WithName("CloseSprintByPatchV1")
            .WithSummary("Close an active sprint.")
            .WithDescription("Only an Active sprint with all its stories Completed can be closed. Publishes SprintClosedEvent to Kafka before saving the state.")
            .Produces<Sprint>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapDelete("/{id:int}", async (
            [FromRoute(Name = "project-key")] string projectKey, int id, ISprintService service, CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(projectKey, id, cancellationToken);
            return TypedResults.NoContent();
        })
            .WithMetadata(new SprintEndpointMetadata("v1", "delete"))
            .WithName("DeleteSprintV1")
            .WithSummary("Delete a sprint.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static Sprint ToResponse(BusinessSprint sprint) =>
        new(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate, sprint.State, sprint.ProjectId);
}
