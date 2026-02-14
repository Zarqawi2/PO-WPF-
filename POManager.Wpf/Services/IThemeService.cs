using POManager.Core.Configuration;

namespace POManager.Wpf.Services;

public interface IThemeService
{
    IReadOnlyList<ThemeDescriptor> AvailableThemes { get; }

    string CurrentThemeKey { get; }

    string NormalizeTheme(string? themeKey);

    ThemeDescriptor GetDescriptor(string? themeKey);

    void ApplyTheme(string? themeKey);
}

public sealed record ThemeDescriptor(string Key, string Name, string Description);
