using System.ComponentModel;

namespace org.company.api.Endpoints.v1.Models;

/// <summary>Represents a product returned by the API.</summary>
[Description("Represents a product returned by the API.")]
public sealed record Product(
    [property: Description("The product's unique identifier.")]
    int Id,
    [property: Description("The product's name.")]
    string Name,
    [property: Description("The product's price.")]
    decimal Price,
    [property: Description("The creator's token email. Null for products created before audit tracking.")]
    string? CreatedBy,
    [property: Description("The token email of the last user to create or update the product. Null for unchanged legacy products.")]
    string? ChangedBy);