namespace org.company.data.Entities;

public enum SprintState
{
    New,
    Active,
    Closed
}

public static class SprintStateValues
{
    private static readonly IReadOnlyDictionary<SprintState, string> Values = new Dictionary<SprintState, string>
    {
        [SprintState.New] = "New",
        [SprintState.Active] = "Active",
        [SprintState.Closed] = "Closed"
    };

    public static string Format(SprintState state) =>
        Values.TryGetValue(state, out var value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown sprint state.");

    public static bool TryParse(string value, out SprintState state)
    {
        foreach (var pair in Values)
        {
            if (pair.Value == value)
            {
                state = pair.Key;
                return true;
            }
        }

        state = default;
        return false;
    }

    public static SprintState Parse(string value) =>
        TryParse(value, out var state)
            ? state
            : throw new InvalidOperationException($"Unknown sprint state '{value}'.");
}
