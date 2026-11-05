using System.Text.Json;
using System.Text.Json.Serialization;

namespace org.company.api.Models;

/// <summary>Represents a cat breed returned by the API, including additional provider fields.</summary>
public sealed record CatBreed
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public string? Temperament { get; init; }
    public string? Origin { get; init; }

    [JsonPropertyName("life_span")]
    public string? LifeSpan { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; init; }
}