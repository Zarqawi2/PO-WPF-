using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POManager.Core.Configuration;
using POManager.Wpf.Services;

namespace POManager.Wpf.ViewModels;

public partial class ReportAdjustViewModel(
    AppRuntimeConfiguration configuration,
    IConfigurationPersistenceService configurationPersistenceService) : ObservableObject
{
    private const string ClassicPresetKey = "classic";
    private const string SimplePresetKey = "simple";
    private const string RoyalPresetKey = "royal";
    private const string EmeraldPresetKey = "emerald";
    private const string MonoPresetKey = "mono";
    private const string WarmPresetKey = "warm";
    private const string MidnightPresetKey = "midnight";
    private const string SunsetPresetKey = "sunset";
    private const string ArcticPresetKey = "arctic";
    private const string ForestPresetKey = "forest";
    private const string CustomPresetKey = "custom";

    private const double MinScalePercent = 70;
    private const double MaxScalePercent = 140;
    private const double MinLogoScalePercent = 50;
    private const double MaxLogoScalePercent = 180;
    private const double MinTitleFont = 18;
    private const double MaxTitleFont = 34;
    private const double MinToWidth = 300;
    private const double MaxToWidth = 600;
    private const double MinItemsRowHeight = 24;
    private const double MaxItemsRowHeight = 52;
    private const double MinSignatureRowHeight = 28;
    private const double MaxSignatureRowHeight = 70;
    private const double MinPdfPageMargin = 8;
    private const double MaxPdfPageMargin = 40;

    [ObservableProperty]
    private double previewScalePercent;

    [ObservableProperty]
    private double logoScalePercent;

    [ObservableProperty]
    private double titleFontSize;

    [ObservableProperty]
    private double toBoxWidth;

    [ObservableProperty]
    private double itemsRowHeight;

    [ObservableProperty]
    private double signatureRowHeight;

    [ObservableProperty]
    private double pdfPageMargin;

    [ObservableProperty]
    private string paperBackgroundColor = ReportingColorDefaults.PaperBackground;

    [ObservableProperty]
    private string titleTextColor = ReportingColorDefaults.TitleText;

    [ObservableProperty]
    private string bodyTextColor = ReportingColorDefaults.BodyText;

    [ObservableProperty]
    private string tableHeaderBackgroundColor = ReportingColorDefaults.TableHeaderBackground;

    [ObservableProperty]
    private string tableHeaderTextColor = ReportingColorDefaults.TableHeaderText;

    [ObservableProperty]
    private string tableRowPrimaryColor = ReportingColorDefaults.TableRowPrimary;

    [ObservableProperty]
    private string tableRowAlternateColor = ReportingColorDefaults.TableRowAlternate;

    [ObservableProperty]
    private string tableBorderColor = ReportingColorDefaults.TableBorder;

    [ObservableProperty]
    private string signatureBackgroundColor = ReportingColorDefaults.SignatureBackground;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string selectedPresetKey = ClassicPresetKey;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    public event Action<bool>? RequestClose;

    public string SelectedPresetName => GetPresetDisplayName(SelectedPresetKey);

    partial void OnSelectedPresetKeyChanged(string value)
    {
        OnPropertyChanged(nameof(SelectedPresetName));
    }

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        LoadFromConfiguration();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        PreviewScalePercent = 100;
        LogoScalePercent = 100;
        TitleFontSize = 25;
        ToBoxWidth = 420;
        ItemsRowHeight = 34;
        SignatureRowHeight = 40;
        PdfPageMargin = 20;
        PaperBackgroundColor = ReportingColorDefaults.PaperBackground;
        TitleTextColor = ReportingColorDefaults.TitleText;
        BodyTextColor = ReportingColorDefaults.BodyText;
        TableHeaderBackgroundColor = ReportingColorDefaults.TableHeaderBackground;
        TableHeaderTextColor = ReportingColorDefaults.TableHeaderText;
        TableRowPrimaryColor = ReportingColorDefaults.TableRowPrimary;
        TableRowAlternateColor = ReportingColorDefaults.TableRowAlternate;
        TableBorderColor = ReportingColorDefaults.TableBorder;
        SignatureBackgroundColor = ReportingColorDefaults.SignatureBackground;
        SelectedPresetKey = ClassicPresetKey;
        StatusMessage = "Default report layout values restored.";
    }

    [RelayCommand]
    private void ApplyPreset(string? key)
    {
        var preset = NormalizePresetKey(key);
        switch (preset)
        {
            case ClassicPresetKey:
                ApplyColors(
                    ReportingColorDefaults.PaperBackground,
                    ReportingColorDefaults.TitleText,
                    ReportingColorDefaults.BodyText,
                    ReportingColorDefaults.TableHeaderBackground,
                    ReportingColorDefaults.TableHeaderText,
                    ReportingColorDefaults.TableRowPrimary,
                    ReportingColorDefaults.TableRowAlternate,
                    ReportingColorDefaults.TableBorder,
                    ReportingColorDefaults.SignatureBackground);
                ApplyLayout(100, 100, 25, 420, 34, 40, 20);
                SelectedPresetKey = ClassicPresetKey;
                StatusMessage = "Preset applied: Classic Navy.";
                break;

            case SimplePresetKey:
                ApplyColors(
                    "#FFFFFF",
                    "#1A1A1A",
                    "#1F1F1F",
                    "#202020",
                    "#FFFFFF",
                    "#F3F3F3",
                    "#ECECEC",
                    "#2B2B2B",
                    "#FFFFFF");
                ApplyLayout(98, 90, 23, 400, 31, 36, 24);
                SelectedPresetKey = SimplePresetKey;
                StatusMessage = "Preset applied: Simple Clean.";
                break;

            case RoyalPresetKey:
                ApplyColors(
                    "#FFFFFF",
                    "#0E3A68",
                    "#10263D",
                    "#155DAA",
                    "#FFFFFF",
                    "#E5F0FB",
                    "#D5E5F8",
                    "#1E4F87",
                    "#FFFFFF");
                ApplyLayout(103, 110, 27, 444, 36, 42, 18);
                SelectedPresetKey = RoyalPresetKey;
                StatusMessage = "Preset applied: Royal Blue.";
                break;

            case EmeraldPresetKey:
                ApplyColors(
                    "#FFFFFF",
                    "#0F5132",
                    "#193526",
                    "#146C43",
                    "#FFFFFF",
                    "#E4F4EC",
                    "#D2EAD9",
                    "#1B5E45",
                    "#FFFFFF");
                ApplyLayout(100, 106, 24, 430, 33, 39, 20);
                SelectedPresetKey = EmeraldPresetKey;
                StatusMessage = "Preset applied: Emerald.";
                break;

            case MonoPresetKey:
                ApplyColors(
                    "#FFFFFF",
                    "#1E1E1E",
                    "#242424",
                    "#3A3A3A",
                    "#FFFFFF",
                    "#EFEFEF",
                    "#E3E3E3",
                    "#353535",
                    "#FFFFFF");
                ApplyLayout(98, 95, 24, 408, 32, 38, 22);
                SelectedPresetKey = MonoPresetKey;
                StatusMessage = "Preset applied: Mono Gray.";
                break;

            case WarmPresetKey:
                ApplyColors(
                    "#FFFDF7",
                    "#382A1E",
                    "#2A2018",
                    "#5E442F",
                    "#FFFFFF",
                    "#F6EEE2",
                    "#EFE4D6",
                    "#6A4E36",
                    "#FFFDF7");
                ApplyLayout(100, 96, 26, 432, 35, 42, 24);
                SelectedPresetKey = WarmPresetKey;
                StatusMessage = "Preset applied: Warm Ivory.";
                break;

            case MidnightPresetKey:
                ApplyColors(
                    "#F8FAFD",
                    "#1A2438",
                    "#1F2D46",
                    "#1F2A3F",
                    "#F7FAFF",
                    "#E7EDF7",
                    "#D8E1EF",
                    "#2C3C58",
                    "#F8FAFD");
                ApplyLayout(104, 112, 28, 452, 36, 42, 18);
                SelectedPresetKey = MidnightPresetKey;
                StatusMessage = "Preset applied: Midnight Pro.";
                break;

            case SunsetPresetKey:
                ApplyColors(
                    "#FFF9F5",
                    "#6B311F",
                    "#4A2A1F",
                    "#AD4F2E",
                    "#FFF9F2",
                    "#FCE7DD",
                    "#F7D6C6",
                    "#9B462A",
                    "#FFF9F5");
                ApplyLayout(101, 106, 26, 438, 35, 41, 19);
                SelectedPresetKey = SunsetPresetKey;
                StatusMessage = "Preset applied: Sunset Copper.";
                break;

            case ArcticPresetKey:
                ApplyColors(
                    "#F6FCFF",
                    "#1C506B",
                    "#1D455A",
                    "#2F7A9C",
                    "#F7FDFF",
                    "#E4F2F9",
                    "#D3E8F2",
                    "#2D6D8A",
                    "#F6FCFF");
                ApplyLayout(103, 108, 26, 440, 34, 40, 18);
                SelectedPresetKey = ArcticPresetKey;
                StatusMessage = "Preset applied: Arctic Ice.";
                break;

            case ForestPresetKey:
                ApplyColors(
                    "#FCFFF8",
                    "#3A512A",
                    "#2F4322",
                    "#587B3C",
                    "#F9FFF2",
                    "#E8F1DB",
                    "#D7E6C4",
                    "#4C6736",
                    "#FCFFF8");
                ApplyLayout(99, 100, 25, 420, 34, 40, 21);
                SelectedPresetKey = ForestPresetKey;
                StatusMessage = "Preset applied: Forest Gold.";
                break;

            default:
                ApplyPreset(ClassicPresetKey);
                break;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        IsBusy = true;
        StatusMessage = string.Empty;

        try
        {
            configuration.Reporting.ThemePresetKey = NormalizePresetKey(SelectedPresetKey);
            configuration.Reporting.PreviewScalePercent = Clamp(PreviewScalePercent, MinScalePercent, MaxScalePercent);
            configuration.Reporting.LogoScalePercent = Clamp(LogoScalePercent, MinLogoScalePercent, MaxLogoScalePercent);
            configuration.Reporting.TitleFontSize = Clamp(TitleFontSize, MinTitleFont, MaxTitleFont);
            configuration.Reporting.ToBoxWidth = Clamp(ToBoxWidth, MinToWidth, MaxToWidth);
            configuration.Reporting.ItemsRowHeight = Clamp(ItemsRowHeight, MinItemsRowHeight, MaxItemsRowHeight);
            configuration.Reporting.SignatureRowHeight = Clamp(SignatureRowHeight, MinSignatureRowHeight, MaxSignatureRowHeight);
            configuration.Reporting.PdfPageMargin = Clamp(PdfPageMargin, MinPdfPageMargin, MaxPdfPageMargin);
            configuration.Reporting.PaperBackgroundColor = NormalizeColor(PaperBackgroundColor, ReportingColorDefaults.PaperBackground);
            configuration.Reporting.TitleTextColor = NormalizeColor(TitleTextColor, ReportingColorDefaults.TitleText);
            configuration.Reporting.BodyTextColor = NormalizeColor(BodyTextColor, ReportingColorDefaults.BodyText);
            configuration.Reporting.TableHeaderBackgroundColor = NormalizeColor(TableHeaderBackgroundColor, ReportingColorDefaults.TableHeaderBackground);
            configuration.Reporting.TableHeaderTextColor = NormalizeColor(TableHeaderTextColor, ReportingColorDefaults.TableHeaderText);
            configuration.Reporting.TableRowPrimaryColor = NormalizeColor(TableRowPrimaryColor, ReportingColorDefaults.TableRowPrimary);
            configuration.Reporting.TableRowAlternateColor = NormalizeColor(TableRowAlternateColor, ReportingColorDefaults.TableRowAlternate);
            configuration.Reporting.TableBorderColor = NormalizeColor(TableBorderColor, ReportingColorDefaults.TableBorder);
            configuration.Reporting.SignatureBackgroundColor = NormalizeColor(SignatureBackgroundColor, ReportingColorDefaults.SignatureBackground);

            LoadFromConfiguration();

            await configurationPersistenceService.SaveAsync(configuration, CancellationToken.None);
            RequestClose?.Invoke(true);
        }
        catch (Exception exception)
        {
            StatusMessage = $"Failed to save report settings: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }

    private void LoadFromConfiguration()
    {
        PreviewScalePercent = Clamp(configuration.Reporting.PreviewScalePercent, MinScalePercent, MaxScalePercent);
        LogoScalePercent = Clamp(configuration.Reporting.LogoScalePercent, MinLogoScalePercent, MaxLogoScalePercent);
        TitleFontSize = Clamp(configuration.Reporting.TitleFontSize, MinTitleFont, MaxTitleFont);
        ToBoxWidth = Clamp(configuration.Reporting.ToBoxWidth, MinToWidth, MaxToWidth);
        ItemsRowHeight = Clamp(configuration.Reporting.ItemsRowHeight, MinItemsRowHeight, MaxItemsRowHeight);
        SignatureRowHeight = Clamp(configuration.Reporting.SignatureRowHeight, MinSignatureRowHeight, MaxSignatureRowHeight);
        PdfPageMargin = Clamp(configuration.Reporting.PdfPageMargin, MinPdfPageMargin, MaxPdfPageMargin);
        PaperBackgroundColor = NormalizeColor(configuration.Reporting.PaperBackgroundColor, ReportingColorDefaults.PaperBackground);
        TitleTextColor = NormalizeColor(configuration.Reporting.TitleTextColor, ReportingColorDefaults.TitleText);
        BodyTextColor = NormalizeColor(configuration.Reporting.BodyTextColor, ReportingColorDefaults.BodyText);
        TableHeaderBackgroundColor = NormalizeColor(configuration.Reporting.TableHeaderBackgroundColor, ReportingColorDefaults.TableHeaderBackground);
        TableHeaderTextColor = NormalizeColor(configuration.Reporting.TableHeaderTextColor, ReportingColorDefaults.TableHeaderText);
        TableRowPrimaryColor = NormalizeColor(configuration.Reporting.TableRowPrimaryColor, ReportingColorDefaults.TableRowPrimary);
        TableRowAlternateColor = NormalizeColor(configuration.Reporting.TableRowAlternateColor, ReportingColorDefaults.TableRowAlternate);
        TableBorderColor = NormalizeColor(configuration.Reporting.TableBorderColor, ReportingColorDefaults.TableBorder);
        SignatureBackgroundColor = NormalizeColor(configuration.Reporting.SignatureBackgroundColor, ReportingColorDefaults.SignatureBackground);
        SelectedPresetKey = NormalizePresetKey(configuration.Reporting.ThemePresetKey);
    }

    private static double Clamp(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return min;
        }

        return Math.Max(min, Math.Min(max, value));
    }

    private static string NormalizeColor(string? value, string fallback)
    {
        return ReportingColorDefaults.NormalizeHex(value, fallback);
    }

    private void ApplyColors(
        string paperBackground,
        string titleColor,
        string bodyColor,
        string headerBackground,
        string headerText,
        string rowPrimary,
        string rowAlternate,
        string borderColor,
        string signatureBackground)
    {
        PaperBackgroundColor = NormalizeColor(paperBackground, ReportingColorDefaults.PaperBackground);
        TitleTextColor = NormalizeColor(titleColor, ReportingColorDefaults.TitleText);
        BodyTextColor = NormalizeColor(bodyColor, ReportingColorDefaults.BodyText);
        TableHeaderBackgroundColor = NormalizeColor(headerBackground, ReportingColorDefaults.TableHeaderBackground);
        TableHeaderTextColor = NormalizeColor(headerText, ReportingColorDefaults.TableHeaderText);
        TableRowPrimaryColor = NormalizeColor(rowPrimary, ReportingColorDefaults.TableRowPrimary);
        TableRowAlternateColor = NormalizeColor(rowAlternate, ReportingColorDefaults.TableRowAlternate);
        TableBorderColor = NormalizeColor(borderColor, ReportingColorDefaults.TableBorder);
        SignatureBackgroundColor = NormalizeColor(signatureBackground, ReportingColorDefaults.SignatureBackground);
    }

    private void ApplyLayout(
        double scalePercent,
        double logoScalePercent,
        double titleFontSize,
        double toBoxWidth,
        double itemRowHeight,
        double signRowHeight,
        double pageMargin)
    {
        PreviewScalePercent = Clamp(scalePercent, MinScalePercent, MaxScalePercent);
        LogoScalePercent = Clamp(logoScalePercent, MinLogoScalePercent, MaxLogoScalePercent);
        TitleFontSize = Clamp(titleFontSize, MinTitleFont, MaxTitleFont);
        ToBoxWidth = Clamp(toBoxWidth, MinToWidth, MaxToWidth);
        ItemsRowHeight = Clamp(itemRowHeight, MinItemsRowHeight, MaxItemsRowHeight);
        SignatureRowHeight = Clamp(signRowHeight, MinSignatureRowHeight, MaxSignatureRowHeight);
        PdfPageMargin = Clamp(pageMargin, MinPdfPageMargin, MaxPdfPageMargin);
    }

    private static string NormalizePresetKey(string? value)
    {
        var key = value?.Trim().ToLowerInvariant();
        return key switch
        {
            ClassicPresetKey => ClassicPresetKey,
            SimplePresetKey => SimplePresetKey,
            RoyalPresetKey => RoyalPresetKey,
            EmeraldPresetKey => EmeraldPresetKey,
            MonoPresetKey => MonoPresetKey,
            WarmPresetKey => WarmPresetKey,
            MidnightPresetKey => MidnightPresetKey,
            SunsetPresetKey => SunsetPresetKey,
            ArcticPresetKey => ArcticPresetKey,
            ForestPresetKey => ForestPresetKey,
            CustomPresetKey => CustomPresetKey,
            _ => ClassicPresetKey
        };
    }

    private static string GetPresetDisplayName(string? presetKey)
    {
        var key = NormalizePresetKey(presetKey);
        return key switch
        {
            ClassicPresetKey => "Classic Navy",
            SimplePresetKey => "Simple Clean",
            RoyalPresetKey => "Royal Blue",
            EmeraldPresetKey => "Emerald",
            MonoPresetKey => "Mono Gray",
            WarmPresetKey => "Warm Ivory",
            MidnightPresetKey => "Midnight Pro",
            SunsetPresetKey => "Sunset Copper",
            ArcticPresetKey => "Arctic Ice",
            ForestPresetKey => "Forest Gold",
            CustomPresetKey => "Custom",
            _ => "Classic Navy"
        };
    }
}
