using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

public sealed record StorySprintRequest
{
    [Range(1, int.MaxValue)]
    [Description("The sprint ID, or null to unassign the story.")]
    public required int? SprintId { get; init; }
}
