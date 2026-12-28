namespace org.company.data.Entities;

public enum StoryStatus
{
    New,
    InPreparation,
    Development,
    Test,
    Completed,
    Closed,
    Ready
}

public static class StoryStatusValues
{
    private static readonly IReadOnlyDictionary<StoryStatus, string> Values = new Dictionary<StoryStatus, string>
    {
        [StoryStatus.New] = "New",
        [StoryStatus.InPreparation] = "In preparation",
        [StoryStatus.Ready] = "Ready",
        [StoryStatus.Development] = "Development",
        [StoryStatus.Test] = "Test",
        [StoryStatus.Completed] = "Completed",
        [StoryStatus.Closed] = "Closed"
    };

    public static string Format(StoryStatus status) =>
        Values.TryGetValue(status, out var value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown story status.");

    public static bool TryParse(string value, out StoryStatus status)
    {
        foreach (var pair in Values)
        {
            if (pair.Value == value)
            {
                status = pair.Key;
                return true;
            }
        }

        status = default;
        return false;
    }

    public static StoryStatus Parse(string value) =>
        TryParse(value, out var status)
            ? status
            : throw new InvalidOperationException($"Unknown story status '{value}'.");
}
