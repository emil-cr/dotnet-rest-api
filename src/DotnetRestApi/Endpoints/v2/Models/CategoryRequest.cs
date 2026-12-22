using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v2.Models;

[Description("Payload for creating or replacing a category in API V2.")]
public sealed record CategoryRequest
{
    [Description("The category's display name.")]
    [Required(AllowEmptyStrings = false), MaxLength(200)]
    public required string DisplayName { get; init; }
}
