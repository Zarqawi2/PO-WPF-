namespace POManager.Core.Utilities;

public static class CsvParser
{
    public static IReadOnlyList<string> ToList(string? csv, IEnumerable<string>? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            return fallback?.ToList() ?? [];
        }

        var parsed = csv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (parsed.Count == 0 && fallback is not null)
        {
            return fallback.ToList();
        }

        return parsed;
    }

    public static string Normalize(string? csv, IEnumerable<string>? fallback = null)
    {
        return string.Join(',', ToList(csv, fallback));
    }
}
