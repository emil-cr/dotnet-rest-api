using System.ComponentModel;

namespace org.company.api.Models;

[Description("Represents a category returned by the API.")]
public sealed record Category(
    [Description("The category's unique identifier.")] 
    int Id,
    [Description("The category's display name.")] 
    string Name
);