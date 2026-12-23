using System.ComponentModel;

namespace org.company.api.Endpoints.v1.Models;

[Description("Represents a project returned by the API.")]
public sealed record Project(
    [property: Description("The project's unique identifier.")] int Id,
    [property: Description("The unique five-letter project key.")] string Key,
    [property: Description("The project's display name.")] string DisplayName,
    [property: Description("The project's description.")] string Description);
