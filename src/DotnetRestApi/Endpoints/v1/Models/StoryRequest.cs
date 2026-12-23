using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

[Description("Payload for creating or replacing a story.")]
public sealed record StoryRequest : IValidatableObject
{
    [Required(AllowEmptyStrings = false), MaxLength(200)]
    public required string Name { get; init; }

    [Required(AllowEmptyStrings = true)]
    public required string Description { get; init; }

    [Required(AllowEmptyStrings = false)]
    [RegularExpression(@"\A(?:New|In preparation|Development|Test|Completed|Closed)\z",
        ErrorMessage = "Status must be New, In preparation, Development, Test, Completed, or Closed.")]
    public string Status { get; init; } = "New";

    [Range(1, int.MaxValue)]
    public required int ProjectId { get; init; }

    [Range(1, int.MaxValue)]
    public int? SprintId { get; init; }

    [Description("Optional story points: 1, 2, 3, 5, 8, 13, or 20.")]
    public int? StoryPoints { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StoryPoints is not (null or 1 or 2 or 3 or 5 or 8 or 13 or 20))
        {
            yield return new ValidationResult("Story points must be 1, 2, 3, 5, 8, 13, or 20.", [nameof(StoryPoints)]);
        }
    }
}
