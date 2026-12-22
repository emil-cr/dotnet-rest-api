using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

[Description("Payload for creating or replacing a project.")]
public sealed record ProjectRequest
{
    [Description("The project's display name.")]
    [Required(AllowEmptyStrings = false), MaxLength(200)]
    public required string DisplayName { get; init; }

    [Description("The project's description.")]
    [Required(AllowEmptyStrings = false)]
    public required string Description { get; init; }
}
