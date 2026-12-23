using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

public sealed record SprintStateRequest
{
    [Required(AllowEmptyStrings = false)]
    [Description("The desired next state: Active or Closed.")]
    public required string State { get; init; }
}
