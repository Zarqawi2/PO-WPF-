using System.Globalization;

namespace POManager.Core.Configuration;

public static class ReportingColorDefaults
{
    public const string PaperBackground = "#FFFFFF";

    public const string TitleText = "#000000";

    public const string BodyText = "#000000";

    public const string TableHeaderBackground = "#0E1A37";

    public const string TableHeaderText = "#FFFFFF";

    public const string TableRowPrimary = "#D9E3F1";

    public const string TableRowAlternate = "#C9D6E6";

    public const string TableBorder = "#000000";

    public const string SignatureBackground = "#FFFFFF";

    public static string NormalizeHex(string? value, string fallback)
    {
        if (TryNormalize(value, out var normalized))
        {
            return normalized;
        }

        if (TryNormalize(fallback, out normalized))
        {
            return normalized;
        }

        return "#000000";
    }

    private static bool TryNormalize(string? value, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var candidate = value.Trim();
        if (candidate.StartsWith('#'))
        {
            candidate = candidate[1..];
        }

        if (candidate.Length != 6)
        {
            return false;
        }

        if (!int.TryParse(candidate, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
        {
            return false;
        }

        normalized = $"#{candidate.ToUpperInvariant()}";
        return true;
    }
}
