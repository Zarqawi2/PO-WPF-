using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POManager.Core.Abstractions;
using POManager.Core.Configuration;
using POManager.Core.Constants;
using POManager.Core.Entities;
using POManager.Wpf.Models;
using POManager.Wpf.Services;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace POManager.Wpf.ViewModels;

public partial class CompanySettingsViewModel(
    ICompanySettingsService companySettingsService,
    IBackupRestoreService backupRestoreService,
    IDialogService dialogService,
    IConfigurationPersistenceService configurationPersistenceService,
    AppRuntimeConfiguration configuration,
    IThemeService themeService,
    IAppFontService appFontService,
    BootstrappedEnvironment environment) : ObservableObject
{
    private Guid id;

    private bool initialized;

    private string loadedThemeKey = ThemeKeys.ArcticBlue;

    private string loadedFontFamily = AppearanceDefaults.DefaultFontFamily;

    private double loadedFontSize = AppearanceDefaults.DefaultFontSize;

    [ObservableProperty]
    private string companyName = DefaultValues.CompanyName;

    [ObservableProperty]
    private string address1 = DefaultValues.Address1;

    [ObservableProperty]
    private string address2 = DefaultValues.Address2;

    [ObservableProperty]
    private string address3 = DefaultValues.Address3;

    [ObservableProperty]
    private string postalCode = DefaultValues.PostalCode;

    [ObservableProperty]
    private string? logoPath;

    [ObservableProperty]
    private string unitsCsv = string.Join(',', DefaultValues.DefaultUnits);

    [ObservableProperty]
    private string managersCsv = string.Join(',', DefaultValues.DefaultManagers);

    [ObservableProperty]
    private string defaultFormCreator = DefaultValues.DefaultManagers[0];

    [ObservableProperty]
    private string defaultProductionManager = DefaultValues.DefaultManagers[1];

    [ObservableProperty]
    private string defaultManager = DefaultValues.DefaultManagers[2];

    [ObservableProperty]
    private string newAdminPin = string.Empty;

    [ObservableProperty]
    private string confirmAdminPin = string.Empty;

    [ObservableProperty]
    private bool clearAdminPin;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private Brush statusBrush = Brushes.IndianRed;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string autoBackupPath = string.Empty;

    [ObservableProperty]
    private bool enableAutoBackup = true;

    [ObservableProperty]
    private string selectedThemeKey = ThemeKeys.ArcticBlue;

    [ObservableProperty]
    private string selectedThemeName = "Arctic Blue";

    [ObservableProperty]
    private string selectedFontFamily = AppearanceDefaults.DefaultFontFamily;

    [ObservableProperty]
    private double selectedFontSize = AppearanceDefaults.DefaultFontSize;

    public IReadOnlyList<ThemeDescriptor> ThemeOptions => themeService.AvailableThemes;

    public IReadOnlyList<string> FontFamilyOptions => appFontService.AvailableFonts;

    public IReadOnlyList<double> FontSizeOptions => appFontService.AvailableFontSizes;

    public string? ResolvedLogoPath
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(LogoPath) && File.Exists(LogoPath))
            {
                return LogoPath;
            }

            var assetDirectory = Path.Combine(AppContext.BaseDirectory, "Assets");
            var candidates = new[] { "default-logo.png", "default-logo.jpg", "default-logo.jpeg" };
            foreach (var fileName in candidates)
            {
                var defaultLogoPath = Path.Combine(assetDirectory, fileName);
                if (File.Exists(defaultLogoPath))
                {
                    return defaultLogoPath;
                }
            }

            return null;
        }
    }

    public event Action<bool>? RequestClose;

    partial void OnLogoPathChanged(string? value)
    {
        OnPropertyChanged(nameof(ResolvedLogoPath));
    }

    partial void OnStatusMessageChanged(string value)
    {
        StatusBrush = value.StartsWith("Error:", StringComparison.OrdinalIgnoreCase)
            ? Brushes.IndianRed
            : Brushes.SeaGreen;
    }

    partial void OnSelectedFontFamilyChanged(string value)
    {
        if (!initialized)
        {
            return;
        }

        var normalized = appFontService.NormalizeFontFamily(value);
        if (!string.Equals(value, normalized, StringComparison.Ordinal))
        {
            SelectedFontFamily = normalized;
            return;
        }

        appFontService.ApplyFontFamily(normalized);
        StatusMessage = $"Font preview: {normalized}.";
    }

    partial void OnSelectedFontSizeChanged(double value)
    {
        if (!initialized)
        {
            return;
        }

        var normalized = appFontService.NormalizeFontSize(value);
        if (Math.Abs(value - normalized) > 0.001d)
        {
            SelectedFontSize = normalized;
            return;
        }

        appFontService.ApplyFontSize(normalized);
        StatusMessage = $"Font size preview: {normalized:0.#}.";
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (initialized)
        {
            return;
        }

        AutoBackupPath = environment.BackupDirectory;
        EnableAutoBackup = configuration.Setup.EnableAutoBackup;

        var settings = await companySettingsService.GetAsync(cancellationToken);
        id = settings.Id;
        CompanyName = settings.CompanyName;
        Address1 = settings.Address1;
        Address2 = settings.Address2;
        Address3 = settings.Address3;
        PostalCode = settings.PostalCode;
        LogoPath = settings.LogoPath;
        UnitsCsv = settings.UnitsCsv;
        ManagersCsv = settings.ManagersCsv;
        DefaultFormCreator = settings.DefaultFormCreator;
        DefaultProductionManager = settings.DefaultProductionManager;
        DefaultManager = settings.DefaultManager;

        loadedThemeKey = themeService.NormalizeTheme(configuration.Appearance.Theme);
        SelectedThemeKey = loadedThemeKey;
        SelectedThemeName = themeService.GetDescriptor(loadedThemeKey).Name;
        themeService.ApplyTheme(loadedThemeKey);

        loadedFontFamily = appFontService.NormalizeFontFamily(configuration.Appearance.FontFamily);
        SelectedFontFamily = loadedFontFamily;
        appFontService.ApplyFontFamily(loadedFontFamily);

        loadedFontSize = appFontService.NormalizeFontSize(configuration.Appearance.FontSize);
        SelectedFontSize = loadedFontSize;
        appFontService.ApplyFontSize(loadedFontSize);

        initialized = true;
    }

    [RelayCommand]
    private void CopyAutoBackupPath()
    {
        if (string.IsNullOrWhiteSpace(AutoBackupPath))
        {
            StatusMessage = "Error: Auto backup path is empty.";
            return;
        }

        try
        {
            Clipboard.SetText(AutoBackupPath);
            StatusMessage = "Auto backup path copied.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Error: Failed to copy path: {exception.Message}";
        }
    }

    [RelayCommand]
    private void SelectTheme(string? themeKey)
    {
        var normalized = themeService.NormalizeTheme(themeKey);
        if (string.Equals(SelectedThemeKey, normalized, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        SelectedThemeKey = normalized;
        var descriptor = themeService.GetDescriptor(normalized);
        SelectedThemeName = descriptor.Name;
        themeService.ApplyTheme(normalized);
        StatusMessage = $"Theme preview: {descriptor.Name}.";
    }

    [RelayCommand]
    private void BrowseLogo()
    {
        var selected = dialogService.PickImageFile();
        if (!string.IsNullOrWhiteSpace(selected))
        {
            LogoPath = selected;
            StatusMessage = "Logo selected.";
        }
    }

    [RelayCommand]
    private void ClearLogo()
    {
        LogoPath = string.Empty;
        StatusMessage = "Custom logo cleared. Default logo will be used.";
    }

    [RelayCommand]
    private void ApplyDefaults()
    {
        CompanyName = DefaultValues.CompanyName;
        Address1 = DefaultValues.Address1;
        Address2 = DefaultValues.Address2;
        Address3 = DefaultValues.Address3;
        PostalCode = DefaultValues.PostalCode;
        UnitsCsv = string.Join(',', DefaultValues.DefaultUnits);
        ManagersCsv = string.Join(',', DefaultValues.DefaultManagers);
        DefaultFormCreator = DefaultValues.DefaultManagers[0];
        DefaultProductionManager = DefaultValues.DefaultManagers[1];
        DefaultManager = DefaultValues.DefaultManagers[2];
        SelectedFontFamily = appFontService.DefaultFontFamily;
        SelectedFontSize = appFontService.DefaultFontSize;
        StatusMessage = "Default setting template applied.";
    }

    [RelayCommand]
    private void NormalizeLists()
    {
        UnitsCsv = NormalizeCsv(UnitsCsv, forceUppercase: true);
        ManagersCsv = NormalizeCsv(ManagersCsv, forceUppercase: false);
        StatusMessage = "Units and managers list normalized.";
    }

    [RelayCommand]
    private void OpenPdfThemeStudio()
    {
        var saved = dialogService.ShowReportAdjustDialog();
        if (saved)
        {
            StatusMessage = "PDF theme updated.";
        }
    }

    [RelayCommand]
    private async Task BackupDatabaseAsync()
    {
        var suggestedFileName = $"pomanager_{DateTime.Now:yyyyMMdd_HHmmss}.backup";
        var savePath = dialogService.PickBackupSavePath(suggestedFileName, environment.BackupDirectory);
        if (string.IsNullOrWhiteSpace(savePath))
        {
            StatusMessage = "Backup canceled.";
            return;
        }

        var outputDirectory = Path.GetDirectoryName(savePath);
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            StatusMessage = "Error: Invalid backup path.";
            return;
        }

        IsBusy = true;
        try
        {
            var result = await backupRestoreService.BackupAsync(outputDirectory, CancellationToken.None);
            if (!result.IsSuccess || string.IsNullOrWhiteSpace(result.Value))
            {
                StatusMessage = $"Error: {result.Message}";
                return;
            }

            var actualPath = result.Value;
            if (!string.Equals(actualPath, savePath, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Move(actualPath, savePath, overwrite: true);
                    actualPath = savePath;
                }
                catch (Exception moveEx)
                {
                    StatusMessage = $"Error: Backup created but failed to move file: {moveEx.Message}";
                    return;
                }
            }

            StatusMessage = $"Backup created: {actualPath}";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Error: Backup failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RestoreDatabaseAsync()
    {
        var backupFile = dialogService.PickBackupFile();
        if (string.IsNullOrWhiteSpace(backupFile))
        {
            return;
        }

        if (!dialogService.Confirm("Restore will overwrite existing data. Continue?", "Restore"))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await backupRestoreService.RestoreAsync(backupFile, CancellationToken.None);
            if (!result.IsSuccess)
            {
                StatusMessage = $"Error: {result.Message}";
                return;
            }

            StatusMessage = "Restore completed.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Error: Restore failed: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!Validate(out var message))
        {
            StatusMessage = $"Error: {message}";
            return;
        }

        IsBusy = true;

        try
        {
            var settings = new CompanySettings
            {
                Id = id,
                CompanyName = CompanyName,
                Address1 = Address1,
                Address2 = Address2,
                Address3 = Address3,
                PostalCode = PostalCode,
                LogoPath = LogoPath,
                UnitsCsv = UnitsCsv,
                ManagersCsv = ManagersCsv,
                DefaultFormCreator = DefaultFormCreator,
                DefaultProductionManager = DefaultProductionManager,
                DefaultManager = DefaultManager
            };

            string? pinPayload = null;
            if (ClearAdminPin)
            {
                pinPayload = string.Empty;
            }
            else if (!string.IsNullOrWhiteSpace(NewAdminPin))
            {
                pinPayload = NewAdminPin;
            }

            var result = await companySettingsService.SaveAsync(settings, pinPayload, CancellationToken.None);
            if (!result.IsSuccess)
            {
                StatusMessage = $"Error: {result.Message}";
                return;
            }

            configuration.Appearance.Theme = themeService.NormalizeTheme(SelectedThemeKey);
            configuration.Appearance.FontFamily = appFontService.NormalizeFontFamily(SelectedFontFamily);
            configuration.Appearance.FontSize = appFontService.NormalizeFontSize(SelectedFontSize);
            configuration.Setup.EnableAutoBackup = EnableAutoBackup;
            await configurationPersistenceService.SaveAsync(configuration, CancellationToken.None);

            loadedThemeKey = configuration.Appearance.Theme;
            SelectedThemeKey = loadedThemeKey;
            SelectedThemeName = themeService.GetDescriptor(loadedThemeKey).Name;
            themeService.ApplyTheme(loadedThemeKey);

            loadedFontFamily = configuration.Appearance.FontFamily;
            SelectedFontFamily = loadedFontFamily;
            appFontService.ApplyFontFamily(loadedFontFamily);

            loadedFontSize = configuration.Appearance.FontSize;
            SelectedFontSize = loadedFontSize;
            appFontService.ApplyFontSize(loadedFontSize);

            RequestClose?.Invoke(true);
        }
        catch (Exception exception)
        {
            StatusMessage = $"Error: Failed to save settings: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        RevertUnsavedTheme();
        RequestClose?.Invoke(false);
    }

    public void RevertUnsavedTheme()
    {
        var normalizedLoaded = themeService.NormalizeTheme(loadedThemeKey);
        var normalizedCurrent = themeService.NormalizeTheme(SelectedThemeKey);
        if (!string.Equals(normalizedLoaded, normalizedCurrent, StringComparison.OrdinalIgnoreCase))
        {
            SelectedThemeKey = normalizedLoaded;
            SelectedThemeName = themeService.GetDescriptor(normalizedLoaded).Name;
            themeService.ApplyTheme(normalizedLoaded);
        }

        var normalizedLoadedFont = appFontService.NormalizeFontFamily(loadedFontFamily);
        var normalizedCurrentFont = appFontService.NormalizeFontFamily(SelectedFontFamily);
        if (!string.Equals(normalizedLoadedFont, normalizedCurrentFont, StringComparison.OrdinalIgnoreCase))
        {
            SelectedFontFamily = normalizedLoadedFont;
            appFontService.ApplyFontFamily(normalizedLoadedFont);
        }

        var normalizedLoadedFontSize = appFontService.NormalizeFontSize(loadedFontSize);
        var normalizedCurrentFontSize = appFontService.NormalizeFontSize(SelectedFontSize);
        if (Math.Abs(normalizedLoadedFontSize - normalizedCurrentFontSize) > 0.001d)
        {
            SelectedFontSize = normalizedLoadedFontSize;
            appFontService.ApplyFontSize(normalizedLoadedFontSize);
        }
    }

    private bool Validate(out string message)
    {
        if (string.IsNullOrWhiteSpace(CompanyName))
        {
            message = "Company name is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(UnitsCsv))
        {
            message = "Units list is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(ManagersCsv))
        {
            message = "Managers list is required.";
            return false;
        }

        if (!ClearAdminPin && !string.IsNullOrWhiteSpace(NewAdminPin) && NewAdminPin != ConfirmAdminPin)
        {
            message = "Admin PIN confirmation does not match.";
            return false;
        }

        message = string.Empty;
        return true;
    }

    private static string NormalizeCsv(string? value, bool forceUppercase)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var items = (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => forceUppercase ? x.ToUpperInvariant() : x)
            .Where(x => seen.Add(x))
            .ToList();

        return string.Join(", ", items);
    }
}
