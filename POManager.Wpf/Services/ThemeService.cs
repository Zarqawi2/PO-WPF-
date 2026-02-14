using POManager.Core.Configuration;
using System.Windows;
using System.Windows.Media;

namespace POManager.Wpf.Services;

public sealed class ThemeService : IThemeService
{
    private static readonly ThemeDescriptor[] descriptors =
    [
        new(ThemeKeys.ArcticBlue, "Arctic Blue", "Clean blue professional look"),
        new(ThemeKeys.EmeraldMint, "Emerald Mint", "Fresh green productivity theme"),
        new(ThemeKeys.WarmSand, "Warm Sand", "Comfort warm contrast palette"),
        new(ThemeKeys.MidnightSlate, "Midnight Slate", "Bold slate-blue premium workspace"),
        new(ThemeKeys.RoseQuartz, "Rose Quartz", "Soft rose modern studio look")
    ];

    private static readonly Dictionary<string, ThemePalette> palettes = new(StringComparer.OrdinalIgnoreCase)
    {
        [ThemeKeys.ArcticBlue] = new ThemePalette(
            WindowStart: "#E9F4FB",
            WindowMiddle: "#D8EBF8",
            WindowEnd: "#F1F8FD",
            PrimaryBlue: "#1778B8",
            PrimaryBlueDark: "#0F4F81",
            InfoBlue: "#2F6FD6",
            SuccessGreen: "#1F8E5A",
            DangerRed: "#BC3C3C",
            WarningAmber: "#C7861E",
            PrimaryTeal: "#1D9C7A",
            AccentOrange: "#D58A1C",
            SurfaceBorder: "#C8D9EA",
            CardBackground: "#FFFFFF",
            InputBackground: "#F8FBFF",
            MutedText: "#5A6E84",
            AppText: "#1F2A38",
            HeadingText: "#14304A",
            SubtlePanelBackground: "#F7FBFF",
            SubtlePanelAltBackground: "#F1F7FD",
            ControlBorder: "#ABC1D7",
            ControlHoverBorder: "#7FA7C8",
            InfoSoftBackground: "#EAF3FF",
            InfoSoftBorder: "#8EB4E8",
            InfoSoftText: "#124E8A",
            SuccessSoftBackground: "#EAF8F1",
            SuccessSoftBorder: "#97D1B6",
            SuccessSoftText: "#146B43",
            DangerSoftBackground: "#FFF0F0",
            DangerSoftBorder: "#E0AAAA",
            DangerSoftText: "#9C1B1B",
            WarningSoftBackground: "#FFF7EA",
            WarningSoftBorder: "#E2BE86",
            WarningSoftText: "#8A5808",
            NeutralSoftBackground: "#F6FAFE",
            NeutralSoftBorder: "#AFC6DE",
            NeutralSoftText: "#1F486B",
            DataGridHeaderBackground: "#DCEBFA",
            DataGridHeaderBorder: "#B8CCE1",
            DataGridHeaderText: "#16324A",
            DataGridRowBackground: "#FFFFFF",
            DataGridRowAlternateBackground: "#F3F8FE",
            DataGridCellBorder: "#D7E2ED",
            DataGridSelectionBackground: "#D8E9FD",
            DataGridSelectionText: "#12324B",
            DialogBackground: "#FFFFFF",
            DialogFooterBackground: "#F8FBFF"),

        [ThemeKeys.EmeraldMint] = new ThemePalette(
            WindowStart: "#EAF8F2",
            WindowMiddle: "#D7EEE4",
            WindowEnd: "#F5FCF8",
            PrimaryBlue: "#1B8A72",
            PrimaryBlueDark: "#136453",
            InfoBlue: "#237EA0",
            SuccessGreen: "#207A4D",
            DangerRed: "#B34E3E",
            WarningAmber: "#B9871E",
            PrimaryTeal: "#2CA388",
            AccentOrange: "#C99639",
            SurfaceBorder: "#C5DED4",
            CardBackground: "#FFFFFF",
            InputBackground: "#F5FCF8",
            MutedText: "#4E6F63",
            AppText: "#1F342C",
            HeadingText: "#184437",
            SubtlePanelBackground: "#F0FAF5",
            SubtlePanelAltBackground: "#E7F6EE",
            ControlBorder: "#9FC4B4",
            ControlHoverBorder: "#5E9B83",
            InfoSoftBackground: "#E7F5F9",
            InfoSoftBorder: "#8DBECD",
            InfoSoftText: "#1D5F79",
            SuccessSoftBackground: "#E7F7EF",
            SuccessSoftBorder: "#8CC5A8",
            SuccessSoftText: "#1A6A45",
            DangerSoftBackground: "#FDEEEE",
            DangerSoftBorder: "#DCABAB",
            DangerSoftText: "#973A3A",
            WarningSoftBackground: "#FFF6E9",
            WarningSoftBorder: "#DFC394",
            WarningSoftText: "#7D5A18",
            NeutralSoftBackground: "#EFF8F4",
            NeutralSoftBorder: "#A9CCBE",
            NeutralSoftText: "#285F4A",
            DataGridHeaderBackground: "#DDEFE7",
            DataGridHeaderBorder: "#B8D5C7",
            DataGridHeaderText: "#1F4B3A",
            DataGridRowBackground: "#FFFFFF",
            DataGridRowAlternateBackground: "#F2FAF6",
            DataGridCellBorder: "#D2E5DC",
            DataGridSelectionBackground: "#D6ECE1",
            DataGridSelectionText: "#1D4234",
            DialogBackground: "#FFFFFF",
            DialogFooterBackground: "#F2FAF6"),

        [ThemeKeys.WarmSand] = new ThemePalette(
            WindowStart: "#FFF6EA",
            WindowMiddle: "#FBE7CF",
            WindowEnd: "#FFFDF8",
            PrimaryBlue: "#AF6B20",
            PrimaryBlueDark: "#824C14",
            InfoBlue: "#AD6A24",
            SuccessGreen: "#4E7D43",
            DangerRed: "#B4503E",
            WarningAmber: "#C0831E",
            PrimaryTeal: "#7C8D45",
            AccentOrange: "#CB8A30",
            SurfaceBorder: "#E2D2BE",
            CardBackground: "#FFFFFF",
            InputBackground: "#FFFCF6",
            MutedText: "#6B5B49",
            AppText: "#3D3125",
            HeadingText: "#4B3A29",
            SubtlePanelBackground: "#FFF9F1",
            SubtlePanelAltBackground: "#FFF3E2",
            ControlBorder: "#D5BEA1",
            ControlHoverBorder: "#BA9264",
            InfoSoftBackground: "#FFF2E3",
            InfoSoftBorder: "#D8B38A",
            InfoSoftText: "#7A4E21",
            SuccessSoftBackground: "#F1F6E9",
            SuccessSoftBorder: "#B9C89B",
            SuccessSoftText: "#456738",
            DangerSoftBackground: "#FDEEEE",
            DangerSoftBorder: "#E1B3A8",
            DangerSoftText: "#8D3327",
            WarningSoftBackground: "#FFF3DF",
            WarningSoftBorder: "#DBBA86",
            WarningSoftText: "#7B5216",
            NeutralSoftBackground: "#FFF8ED",
            NeutralSoftBorder: "#D8C2A5",
            NeutralSoftText: "#6D5130",
            DataGridHeaderBackground: "#F4E4CF",
            DataGridHeaderBorder: "#D9C2A2",
            DataGridHeaderText: "#5D472D",
            DataGridRowBackground: "#FFFFFF",
            DataGridRowAlternateBackground: "#FFF9EF",
            DataGridCellBorder: "#EADBC7",
            DataGridSelectionBackground: "#F6E3C6",
            DataGridSelectionText: "#5C4328",
            DialogBackground: "#FFFFFF",
            DialogFooterBackground: "#FFF8EF"),

        [ThemeKeys.MidnightSlate] = new ThemePalette(
            WindowStart: "#E8EEF8",
            WindowMiddle: "#D8E1F0",
            WindowEnd: "#F4F7FC",
            PrimaryBlue: "#2E5F9E",
            PrimaryBlueDark: "#1F3F6B",
            InfoBlue: "#3F77C8",
            SuccessGreen: "#2E8664",
            DangerRed: "#B14A55",
            WarningAmber: "#A47A2C",
            PrimaryTeal: "#2E7E8C",
            AccentOrange: "#B97A3C",
            SurfaceBorder: "#B9C8DD",
            CardBackground: "#FFFFFF",
            InputBackground: "#F7FAFF",
            MutedText: "#53617A",
            AppText: "#1D2A3D",
            HeadingText: "#1B3357",
            SubtlePanelBackground: "#EEF3FB",
            SubtlePanelAltBackground: "#E5ECF8",
            ControlBorder: "#98AECF",
            ControlHoverBorder: "#6F8FB7",
            InfoSoftBackground: "#E6EEFD",
            InfoSoftBorder: "#8EA8D7",
            InfoSoftText: "#204B88",
            SuccessSoftBackground: "#E7F4EF",
            SuccessSoftBorder: "#92C6B0",
            SuccessSoftText: "#1F674D",
            DangerSoftBackground: "#FDEEEF",
            DangerSoftBorder: "#D9A8AE",
            DangerSoftText: "#8C2F3B",
            WarningSoftBackground: "#F9F2E5",
            WarningSoftBorder: "#D6BF94",
            WarningSoftText: "#7B5A1F",
            NeutralSoftBackground: "#EEF3FA",
            NeutralSoftBorder: "#A8BAD7",
            NeutralSoftText: "#2A496F",
            DataGridHeaderBackground: "#D5E0F2",
            DataGridHeaderBorder: "#AEBFD9",
            DataGridHeaderText: "#1C355A",
            DataGridRowBackground: "#FFFFFF",
            DataGridRowAlternateBackground: "#F4F7FD",
            DataGridCellBorder: "#D2DEEF",
            DataGridSelectionBackground: "#D8E4F8",
            DataGridSelectionText: "#17335B",
            DialogBackground: "#FFFFFF",
            DialogFooterBackground: "#F4F7FD"),

        [ThemeKeys.RoseQuartz] = new ThemePalette(
            WindowStart: "#FFF1F5",
            WindowMiddle: "#FDE4EC",
            WindowEnd: "#FFF9FB",
            PrimaryBlue: "#B0527E",
            PrimaryBlueDark: "#80365A",
            InfoBlue: "#C65E87",
            SuccessGreen: "#4C866D",
            DangerRed: "#BA4A5C",
            WarningAmber: "#B07A2F",
            PrimaryTeal: "#4B8A8F",
            AccentOrange: "#C67F46",
            SurfaceBorder: "#E7C8D5",
            CardBackground: "#FFFFFF",
            InputBackground: "#FFF8FB",
            MutedText: "#7A5969",
            AppText: "#3B2731",
            HeadingText: "#5A2F44",
            SubtlePanelBackground: "#FFF5F8",
            SubtlePanelAltBackground: "#FEEAF1",
            ControlBorder: "#D9AEC1",
            ControlHoverBorder: "#BE86A0",
            InfoSoftBackground: "#FCEAF2",
            InfoSoftBorder: "#D79BB5",
            InfoSoftText: "#7F3C5C",
            SuccessSoftBackground: "#EDF8F3",
            SuccessSoftBorder: "#9FCDB9",
            SuccessSoftText: "#2D6F54",
            DangerSoftBackground: "#FFEFF2",
            DangerSoftBorder: "#E5AEB9",
            DangerSoftText: "#963242",
            WarningSoftBackground: "#FFF4E7",
            WarningSoftBorder: "#E2C39D",
            WarningSoftText: "#7D5623",
            NeutralSoftBackground: "#FFF4F8",
            NeutralSoftBorder: "#DDB6C6",
            NeutralSoftText: "#74415A",
            DataGridHeaderBackground: "#F7DDE8",
            DataGridHeaderBorder: "#DDB9C9",
            DataGridHeaderText: "#5F3045",
            DataGridRowBackground: "#FFFFFF",
            DataGridRowAlternateBackground: "#FFF7FA",
            DataGridCellBorder: "#F0D5E1",
            DataGridSelectionBackground: "#F9DEE8",
            DataGridSelectionText: "#5F2C41",
            DialogBackground: "#FFFFFF",
            DialogFooterBackground: "#FFF7FA")
    };

    public IReadOnlyList<ThemeDescriptor> AvailableThemes => descriptors;

    public string CurrentThemeKey { get; private set; } = ThemeKeys.ArcticBlue;

    public string NormalizeTheme(string? themeKey)
    {
        var candidate = themeKey?.Trim();
        return !string.IsNullOrWhiteSpace(candidate) && palettes.ContainsKey(candidate)
            ? candidate
            : ThemeKeys.ArcticBlue;
    }

    public ThemeDescriptor GetDescriptor(string? themeKey)
    {
        var normalized = NormalizeTheme(themeKey);
        return descriptors.First(x => string.Equals(x.Key, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public void ApplyTheme(string? themeKey)
    {
        var normalized = NormalizeTheme(themeKey);
        var palette = palettes[normalized];

        var application = Application.Current;
        if (application is null)
        {
            CurrentThemeKey = normalized;
            return;
        }

        if (application.Dispatcher.CheckAccess())
        {
            ApplyThemeCore(application.Resources, palette);
            CurrentThemeKey = normalized;
            return;
        }

        application.Dispatcher.Invoke(() =>
        {
            ApplyThemeCore(application.Resources, palette);
            CurrentThemeKey = normalized;
        });
    }

    private static void ApplyThemeCore(ResourceDictionary resources, ThemePalette palette)
    {
        SetColorAndBrush(resources, "PrimaryBlue", "PrimaryBlueBrush", palette.PrimaryBlue);
        SetColorAndBrush(resources, "PrimaryBlueDark", "PrimaryBlueDarkBrush", palette.PrimaryBlueDark);
        SetColorAndBrush(resources, "InfoBlue", "InfoBlueBrush", palette.InfoBlue);
        SetColorAndBrush(resources, "SuccessGreen", "SuccessGreenBrush", palette.SuccessGreen);
        SetColorAndBrush(resources, "DangerRed", "DangerRedBrush", palette.DangerRed);
        SetColorAndBrush(resources, "WarningAmber", "WarningAmberBrush", palette.WarningAmber);
        SetColorAndBrush(resources, "PrimaryTeal", "PrimaryTealBrush", palette.PrimaryTeal);
        SetColorAndBrush(resources, "AccentOrange", "AccentOrangeBrush", palette.AccentOrange);
        SetColorAndBrush(resources, "SurfaceBorder", "SurfaceBorderBrush", palette.SurfaceBorder);
        SetColorAndBrush(resources, "CardBackground", "CardBackgroundBrush", palette.CardBackground);
        SetColorAndBrush(resources, "InputBackground", "InputBackgroundBrush", palette.InputBackground);
        SetColorAndBrush(resources, "MutedText", "MutedTextBrush", palette.MutedText);
        SetColorAndBrush(resources, "AppText", "AppTextBrush", palette.AppText);
        SetColorAndBrush(resources, "HeadingText", "HeadingTextBrush", palette.HeadingText);
        SetColorAndBrush(resources, "SubtlePanelBackground", "SubtlePanelBackgroundBrush", palette.SubtlePanelBackground);
        SetColorAndBrush(resources, "SubtlePanelAltBackground", "SubtlePanelAltBackgroundBrush", palette.SubtlePanelAltBackground);
        SetColorAndBrush(resources, "ControlBorder", "ControlBorderBrush", palette.ControlBorder);
        SetColorAndBrush(resources, "ControlHoverBorder", "ControlHoverBorderBrush", palette.ControlHoverBorder);
        SetColorAndBrush(resources, "InfoSoftBackground", "InfoSoftBackgroundBrush", palette.InfoSoftBackground);
        SetColorAndBrush(resources, "InfoSoftBorder", "InfoSoftBorderBrush", palette.InfoSoftBorder);
        SetColorAndBrush(resources, "InfoSoftText", "InfoSoftTextBrush", palette.InfoSoftText);
        SetColorAndBrush(resources, "SuccessSoftBackground", "SuccessSoftBackgroundBrush", palette.SuccessSoftBackground);
        SetColorAndBrush(resources, "SuccessSoftBorder", "SuccessSoftBorderBrush", palette.SuccessSoftBorder);
        SetColorAndBrush(resources, "SuccessSoftText", "SuccessSoftTextBrush", palette.SuccessSoftText);
        SetColorAndBrush(resources, "DangerSoftBackground", "DangerSoftBackgroundBrush", palette.DangerSoftBackground);
        SetColorAndBrush(resources, "DangerSoftBorder", "DangerSoftBorderBrush", palette.DangerSoftBorder);
        SetColorAndBrush(resources, "DangerSoftText", "DangerSoftTextBrush", palette.DangerSoftText);
        SetColorAndBrush(resources, "WarningSoftBackground", "WarningSoftBackgroundBrush", palette.WarningSoftBackground);
        SetColorAndBrush(resources, "WarningSoftBorder", "WarningSoftBorderBrush", palette.WarningSoftBorder);
        SetColorAndBrush(resources, "WarningSoftText", "WarningSoftTextBrush", palette.WarningSoftText);
        SetColorAndBrush(resources, "NeutralSoftBackground", "NeutralSoftBackgroundBrush", palette.NeutralSoftBackground);
        SetColorAndBrush(resources, "NeutralSoftBorder", "NeutralSoftBorderBrush", palette.NeutralSoftBorder);
        SetColorAndBrush(resources, "NeutralSoftText", "NeutralSoftTextBrush", palette.NeutralSoftText);
        SetColorAndBrush(resources, "DataGridHeaderBackground", "DataGridHeaderBackgroundBrush", palette.DataGridHeaderBackground);
        SetColorAndBrush(resources, "DataGridHeaderBorder", "DataGridHeaderBorderBrush", palette.DataGridHeaderBorder);
        SetColorAndBrush(resources, "DataGridHeaderText", "DataGridHeaderTextBrush", palette.DataGridHeaderText);
        SetColorAndBrush(resources, "DataGridRowBackground", "DataGridRowBackgroundBrush", palette.DataGridRowBackground);
        SetColorAndBrush(resources, "DataGridRowAlternateBackground", "DataGridRowAlternateBackgroundBrush", palette.DataGridRowAlternateBackground);
        SetColorAndBrush(resources, "DataGridCellBorder", "DataGridCellBorderBrush", palette.DataGridCellBorder);
        SetColorAndBrush(resources, "DataGridSelectionBackground", "DataGridSelectionBackgroundBrush", palette.DataGridSelectionBackground);
        SetColorAndBrush(resources, "DataGridSelectionText", "DataGridSelectionTextBrush", palette.DataGridSelectionText);
        SetColorAndBrush(resources, "DialogBackground", "DialogBackgroundBrush", palette.DialogBackground);
        SetColorAndBrush(resources, "DialogFooterBackground", "DialogFooterBackgroundBrush", palette.DialogFooterBackground);

        UpdateWindowBackgroundBrush(resources, palette.WindowStart, palette.WindowMiddle, palette.WindowEnd);
    }

    private static void SetColorAndBrush(ResourceDictionary resources, string colorKey, string brushKey, string hex)
    {
        var color = ParseColor(hex);
        resources[colorKey] = color;
        resources[brushKey] = new SolidColorBrush(color);
    }

    private static void UpdateWindowBackgroundBrush(ResourceDictionary resources, string startHex, string middleHex, string endHex)
    {
        var gradient = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        gradient.GradientStops.Add(new GradientStop(ParseColor(startHex), 0));
        gradient.GradientStops.Add(new GradientStop(ParseColor(middleHex), 0.5));
        gradient.GradientStops.Add(new GradientStop(ParseColor(endHex), 1));
        resources["WindowBackgroundBrush"] = gradient;
    }

    private static Color ParseColor(string hex)
    {
        return (Color)ColorConverter.ConvertFromString(hex)!;
    }

    private sealed record ThemePalette(
        string WindowStart,
        string WindowMiddle,
        string WindowEnd,
        string PrimaryBlue,
        string PrimaryBlueDark,
        string InfoBlue,
        string SuccessGreen,
        string DangerRed,
        string WarningAmber,
        string PrimaryTeal,
        string AccentOrange,
        string SurfaceBorder,
        string CardBackground,
        string InputBackground,
        string MutedText,
        string AppText,
        string HeadingText,
        string SubtlePanelBackground,
        string SubtlePanelAltBackground,
        string ControlBorder,
        string ControlHoverBorder,
        string InfoSoftBackground,
        string InfoSoftBorder,
        string InfoSoftText,
        string SuccessSoftBackground,
        string SuccessSoftBorder,
        string SuccessSoftText,
        string DangerSoftBackground,
        string DangerSoftBorder,
        string DangerSoftText,
        string WarningSoftBackground,
        string WarningSoftBorder,
        string WarningSoftText,
        string NeutralSoftBackground,
        string NeutralSoftBorder,
        string NeutralSoftText,
        string DataGridHeaderBackground,
        string DataGridHeaderBorder,
        string DataGridHeaderText,
        string DataGridRowBackground,
        string DataGridRowAlternateBackground,
        string DataGridCellBorder,
        string DataGridSelectionBackground,
        string DataGridSelectionText,
        string DialogBackground,
        string DialogFooterBackground);
}
