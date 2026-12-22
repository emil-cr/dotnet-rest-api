using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v2.Models;

[Description("Payload for creating or replacing a project.")]
public sealed record ProjectRequest
{
    [Description("The project's name.")]
    [Required(AllowEmptyStrings = false), MaxLength(200)]
    public required string Name { get; init; }

    [Description("The project's description.")]
    [Required(AllowEmptyStrings = false)]
    public required string Description { get; init; }
}
