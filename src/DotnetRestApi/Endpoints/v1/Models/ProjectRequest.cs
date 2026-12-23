using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

[Description("Payload for creating a project.")]
public sealed record ProjectRequest : ProjectUpdateRequest
{
    [Description("A unique project key consisting of five uppercase letters.")]
    [Required, StringLength(5, MinimumLength = 5), RegularExpression("^[A-Z]{5}$")]
    public required string Key { get; init; }
}
