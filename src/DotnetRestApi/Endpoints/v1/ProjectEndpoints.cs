using Microsoft.AspNetCore.Http.HttpResults;
using org.company.api.Endpoints.v1.Models;
using org.company.business.Services;
using BusinessProject = org.company.business.Models.Project;

namespace org.company.api.Endpoints.v1;

public static class ProjectEndpoints
{
    public static void MapProjects(this RouteGroupBuilder app)
    {
        var endpoints = app.MapGroup("/projects").WithTags("Projects");
        const string getByIdRoute = "GetProjectByIdV1";

        endpoints.MapGet("/", async (IProjectService service, CancellationToken cancellationToken) =>
            TypedResults.Ok((await service.GetAllAsync(cancellationToken)).Select(ToResponse).ToArray()))
            .WithName("GetProjectsV1")
            .WithSummary("Get all projects.")
            .Produces<Project[]>(StatusCodes.Status200OK);

        endpoints.MapGet("/{id:int}", async (int id, IProjectService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.GetByIdAsync(id, cancellationToken))))
            .WithName(getByIdRoute)
            .WithSummary("Get a project by ID.")
            .Produces<Project>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        endpoints.MapPost("/", async Task<CreatedAtRoute<Project>> (
            ProjectRequest request, IProjectService service, CancellationToken cancellationToken) =>
        {
            var project = await service.CreateAsync(request.DisplayName, request.Description, cancellationToken);
            return TypedResults.CreatedAtRoute(ToResponse(project), getByIdRoute, new { id = project.Id });
        })
            .WithName("CreateProjectV1")
            .WithSummary("Create a project.")
            .WithDescription("The display name and description are required. Names are unique case-insensitively and limited to 200 characters.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapPut("/{id:int}", async (
            int id, ProjectRequest request, IProjectService service, CancellationToken cancellationToken) =>
            TypedResults.Ok(ToResponse(await service.UpdateAsync(id, request.DisplayName, request.Description, cancellationToken))))
            .WithName("UpdateProjectV1")
            .WithSummary("Update a project.")
            .WithDescription("Replaces the display name and description. Names are unique case-insensitively and limited to 200 characters.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        endpoints.MapDelete("/{id:int}", async (int id, IProjectService service, CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return TypedResults.NoContent();
        })
            .WithName("DeleteProjectV1")
            .WithSummary("Delete a project.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static Project ToResponse(BusinessProject project) =>
        new(project.Id, project.Name, project.Description);
}
