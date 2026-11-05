using System.Text.Json;

namespace org.company.business.Models;

public sealed record CatBreed
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public string? Temperament { get; init; }
    public string? Origin { get; init; }
    public string? LifeSpan { get; init; }
    public Dictionary<string, JsonElement>? AdditionalData { get; init; }
}