using Xunit;

namespace org.company.tests;

internal static class MetricAssertions
{
    public static void HasValue(string[] lines, string name, string value, params string[] labels)
    {
        var line = Assert.Single(lines, item =>
            item.StartsWith(name + "{", StringComparison.Ordinal)
            && labels.All(label => item.Contains(label, StringComparison.Ordinal)));
        Assert.EndsWith("} " + value, line.TrimEnd('\r'));
    }
}
