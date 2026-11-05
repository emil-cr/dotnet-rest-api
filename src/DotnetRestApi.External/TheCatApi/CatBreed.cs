using System.Text.Json;
using System.Text.Json.Serialization;

namespace org.company.external.TheCatApi;

/// <summary>Represents a breed returned by The Cat API, including additional upstream fields.</summary>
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