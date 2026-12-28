using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

public sealed record StoryStatusRequest
{
    [Required(AllowEmptyStrings = false)]
    [Description("The desired next status: In preparation, Ready, Development, Test, or Completed.")]
    public required string Status { get; init; }
}
