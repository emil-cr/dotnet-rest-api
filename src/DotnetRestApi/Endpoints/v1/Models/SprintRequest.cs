using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

[Description("Payload for creating or replacing a sprint.")]
public sealed record SprintRequest : IValidatableObject
{
    [Description("The sprint's name.")]
    [Required(AllowEmptyStrings = false), MaxLength(200)]
    public required string Name { get; init; }

    [Description("The sprint's start date in YYYY-MM-DD format.")]
    public required DateOnly StartDate { get; init; }

    [Description("The sprint's end date in YYYY-MM-DD format.")]
    public required DateOnly EndDate { get; init; }

    [Description("The sprint's state: New, Active, or Closed.")]
    [Required(AllowEmptyStrings = false)]
    [RegularExpression(@"\A(?:New|Active|Closed)\z", ErrorMessage = "State must be New, Active, or Closed.")]
    public required string State { get; init; }

    [Description("The owning project's identifier.")]
    [Range(1, int.MaxValue)]
    public required int ProjectId { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndDate < StartDate)
        {
            yield return new ValidationResult("End date must be on or after start date.", [nameof(EndDate)]);
        }
    }
}
