using System.ComponentModel;

namespace org.company.api.Endpoints.v1.Models;

[Description("Represents a story returned by the API.")]
public sealed record Story(
    int Id,
    string Name,
    string Description,
    string Status,
    int ProjectId,
    int? SprintId,
    int? StoryPoints);
