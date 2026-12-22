using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

[Description("Payload for creating or replacing a category.")]
public sealed record CategoryRequest
{
    [Description("The category's name.")]
    [Required(AllowEmptyStrings = false), MaxLength(200)]
    public required string Name { get; init; }
}
