namespace POManager.Wpf.Services;

public interface IAppFontService
{
    IReadOnlyList<string> AvailableFonts { get; }

    IReadOnlyList<double> AvailableFontSizes { get; }

    string CurrentFontFamily { get; }

    string DefaultFontFamily { get; }

    double CurrentFontSize { get; }

    double DefaultFontSize { get; }

    string NormalizeFontFamily(string? fontFamily);

    double NormalizeFontSize(double? fontSize);

    void ApplyFontFamily(string? fontFamily);

    void ApplyFontSize(double? fontSize);
}
