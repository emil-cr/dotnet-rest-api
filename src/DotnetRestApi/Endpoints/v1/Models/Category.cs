using System.ComponentModel;

namespace org.company.api.Endpoints.v1.Models;

[Description("Represents a category returned by the API.")]
public sealed record Category(
    [property: Description("The category's unique identifier.")]
    int Id,
    [property: Description("The category's name.")]
    string Name
);