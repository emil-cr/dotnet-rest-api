using System.ComponentModel;
using System.Text.Json.Serialization;

namespace org.company.api.Endpoints.v2.Models;

[Description("Represents a project returned by the API.")]
public sealed record Project(
    [property: Description("The project's unique identifier.")] int Id,
    [property: Description("The unique five-letter project key.")] string Key,
    [property: Description("The project's name.")] string Name,
    [property: Description("The project's description.")] string Description,
    [property: Description("The UTC time the project was created.")] DateTime CreatedAt);
