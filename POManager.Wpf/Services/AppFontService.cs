using POManager.Core.Configuration;
using System.Windows;
using System.Windows.Media;

namespace POManager.Wpf.Services;

public sealed class AppFontService : IAppFontService
{
    private const string AppFontResourceKey = "AppFontFamily";
    private const string AppFontSizeSmallResourceKey = "AppFontSizeSmall";
    private const string AppFontSizeResourceKey = "AppFontSize";
    private const string AppFontSizeMediumResourceKey = "AppFontSizeMedium";
    private const string AppFontSizeLargeResourceKey = "AppFontSizeLarge";
    private const string AppFontSizeXLResourceKey = "AppFontSizeXL";
    private const string AppFontSizeTitleResourceKey = "AppFontSizeTitle";
    private const string AppFontSizeHeroResourceKey = "AppFontSizeHero";

    private readonly Lazy<IReadOnlyList<string>> availableFonts = new(() =>
        Fonts.SystemFontFamilies
            .Select(x => x.Source)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList());

    private static readonly double[] availableFontSizes = [10, 11, 12, 13, 14, 15, 16, 18];

    public IReadOnlyList<string> AvailableFonts => availableFonts.Value;

    public IReadOnlyList<double> AvailableFontSizes => availableFontSizes;

    public string CurrentFontFamily { get; private set; } = AppearanceDefaults.DefaultFontFamily;

    public string DefaultFontFamily => AppearanceDefaults.DefaultFontFamily;

    public double CurrentFontSize { get; private set; } = AppearanceDefaults.DefaultFontSize;

    public double DefaultFontSize => AppearanceDefaults.DefaultFontSize;

    public string NormalizeFontFamily(string? fontFamily)
    {
        var candidate = (fontFamily ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return DefaultFontFamily;
        }

        var match = AvailableFonts.FirstOrDefault(x => string.Equals(x, candidate, StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(match)
            ? DefaultFontFamily
            : match;
    }

    public void ApplyFontFamily(string? fontFamily)
    {
        var normalized = NormalizeFontFamily(fontFamily);
        CurrentFontFamily = normalized;

        var application = Application.Current;
        if (application is null)
        {
            return;
        }

        var font = new FontFamily(normalized);
        application.Resources[AppFontResourceKey] = font;

        foreach (Window window in application.Windows)
        {
            window.FontFamily = font;
        }
    }

    public double NormalizeFontSize(double? fontSize)
    {
        if (!fontSize.HasValue || double.IsNaN(fontSize.Value) || double.IsInfinity(fontSize.Value))
        {
            return DefaultFontSize;
        }

        var rounded = Math.Round(fontSize.Value, 1);
        return Math.Max(AppearanceDefaults.MinFontSize, Math.Min(AppearanceDefaults.MaxFontSize, rounded));
    }

    public void ApplyFontSize(double? fontSize)
    {
        var normalized = NormalizeFontSize(fontSize);
        CurrentFontSize = normalized;

        var application = Application.Current;
        if (application is null)
        {
            return;
        }

        application.Resources[AppFontSizeSmallResourceKey] = ClampFontSize(normalized - 1.0);
        application.Resources[AppFontSizeResourceKey] = normalized;
        application.Resources[AppFontSizeMediumResourceKey] = ClampFontSize(normalized + 1.0);
        application.Resources[AppFontSizeLargeResourceKey] = ClampFontSize(normalized + 4.0);
        application.Resources[AppFontSizeXLResourceKey] = ClampFontSize(normalized + 6.0);
        application.Resources[AppFontSizeTitleResourceKey] = ClampFontSize(normalized + 10.0);
        application.Resources[AppFontSizeHeroResourceKey] = ClampFontSize(normalized + 18.0);

        foreach (Window window in application.Windows)
        {
            window.FontSize = normalized;
        }
    }

    private static double ClampFontSize(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return AppearanceDefaults.DefaultFontSize;
        }

        return Math.Max(AppearanceDefaults.MinFontSize, Math.Min(AppearanceDefaults.MaxFontSize * 2, Math.Round(value, 1)));
    }
}
