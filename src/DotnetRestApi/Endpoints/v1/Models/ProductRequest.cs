using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace org.company.api.Endpoints.v1.Models;

[Description("Payload for creating or replacing a product.")]
public sealed record ProductRequest
{
    [Description("The product's name.")]
    [Required(AllowEmptyStrings = false), MaxLength(200)]
    public required string Name { get; init; }

    [Description("The product's price.")]
    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public required decimal Price { get; init; }
}
