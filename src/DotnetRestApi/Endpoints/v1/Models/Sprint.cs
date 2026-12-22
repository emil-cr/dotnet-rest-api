using System.ComponentModel;

namespace org.company.api.Endpoints.v1.Models;

[Description("Represents a sprint returned by the API.")]
public sealed record Sprint(
    [property: Description("The sprint's unique identifier.")] int Id,
    [property: Description("The sprint's name.")] string Name,
    [property: Description("The sprint's start date.")] DateOnly StartDate,
    [property: Description("The sprint's end date.")] DateOnly EndDate,
    [property: Description("The sprint's state: New, Active, or Closed.")] string State,
    [property: Description("The owning project's identifier.")] int ProjectId);
