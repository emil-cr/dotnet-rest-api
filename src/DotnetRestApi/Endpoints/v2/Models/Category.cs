using System.ComponentModel;

namespace org.company.api.Endpoints.v2.Models;

[Description("Represents a category returned by the API V2.")]
public sealed record Category(
    [property: Description("The category's unique identifier.")]
    int Id,
    [property: Description("The category's display name.")]
    string DisplayName
);

