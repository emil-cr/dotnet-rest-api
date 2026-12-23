using Microsoft.AspNetCore.Http.HttpResults;
using org.company.api.Endpoints.v1.Models;
using org.company.business.Services;
using BusinessSprint = org.company.business.Models.Sprint;

namespace org.company.api.Endpoints.v1;

public static class SprintEndpoints
{
    public static void MapSprints(this RouteGroupBuilder app)
    {
        app.MapGet("/projects/{projectId:int}/sprints", async (
            int projectId, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetByProjectIdAsync(projectId, cancellationToken)).Select(ToResponse).ToArray()))
            .WithTags("Sprints")
            .WithName("GetProjectSprintsV1")
            .WithSummary("Get all sprints for a project.")
            .WithDescription("Returns an empty list if the project has no sprints.")
            .Produces<Sprint[]>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        var endpoints = app.MapGroup("/sprints").WithTags("Sprints");
        const string getByIdRoute = "GetSprintByIdV1";

        endpoints.MapGet("/", async (ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken)).Select(ToResponse).ToArray()))
            .WithName("GetSprintsV1")
            .WithSummary("Get all sprints.")
            .Produces<Sprint[]>(StatusCodes.Status200OK);

        endpoints.MapGet("/{id:int}", async (int id, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.GetByIdAsync(id, cancellationToken))))
            .WithName(getByIdRoute)
            .WithSummary("Get a sprint by ID.")
            .Produces<Sprint>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost("/", async Task<CreatedAtRoute<Sprint>> (
            SprintRequest request, ISprintService service, CancellationToken cancellationToken) =>
        {
            var sprint = await service.CreateAsync(request.Name, request.StartDate, request.EndDate, request.State, request.ProjectId, cancellationToken);
            return TypedResults.CreatedAtRoute(ToResponse(sprint), getByIdRoute, new { id = sprint.Id });
        })
            .WithName("CreateSprintV1")
            .WithSummary("Create a sprint.")
            .WithDescription("Requires an existing project. Names are unique case-insensitively within a project. State must be New, Active, or Closed.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPut("/{id:int}", async (
            int id, SprintRequest request, ISprintService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateAsync(
                id, request.Name, request.StartDate, request.EndDate, request.State, request.ProjectId, cancellationToken))))
            .WithName("UpdateSprintV1")
            .WithSummary("Update a sprint.")
            .WithDescription("Replaces the sprint's name, dates, state, and project. A sprint with stories cannot be moved to another project.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapDelete("/{id:int}", async (int id, ISprintService service, CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return TypedResults.NoContent();
        })
            .WithName("DeleteSprintV1")
            .WithSummary("Delete a sprint.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static Sprint ToResponse(BusinessSprint sprint) =>
        new(sprint.Id, sprint.Name, sprint.StartDate, sprint.EndDate, sprint.State, sprint.ProjectId);
}
