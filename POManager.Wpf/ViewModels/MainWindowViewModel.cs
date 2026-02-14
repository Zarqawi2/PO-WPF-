using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using POManager.Core.Abstractions;
using POManager.Core.Configuration;
using POManager.Core.Constants;
using POManager.Core.Entities;
using POManager.Core.Models;
using POManager.Wpf.Models;
using POManager.Wpf.Services;

namespace POManager.Wpf.ViewModels;

public partial class MainWindowViewModel(
    IPurchaseOrderService purchaseOrderService,
    ICompanySettingsService companySettingsService,
    IDatabaseMigrationService migrationService,
    IPdfReportService pdfReportService,
    IBackupRestoreService backupRestoreService,
    IDialogService dialogService,
    AppRuntimeConfiguration configuration,
    BootstrappedEnvironment environment,
    ILogger<MainWindowViewModel> logger) : ObservableObject
{
    private readonly SemaphoreSlim searchGate = new(1, 1);

    private CompanySettings? companySettings;

    private Guid currentOrderId;

    private bool initialized;

    public ObservableCollection<PurchaseOrderItemRowViewModel> Items { get; } = [];

    public ObservableCollection<PurchaseOrderListItem> SavedOrders { get; } = [];

    public ObservableCollection<string> Units { get; } = [];

    public ObservableCollection<string> Managers { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveRowCommand))]
    private PurchaseOrderItemRowViewModel? selectedItem;

    [ObservableProperty]
    private string toName = string.Empty;

    [ObservableProperty]
    private string formNo = string.Empty;

    [ObservableProperty]
    private DateTime poDate = DateTime.Today;

    [ObservableProperty]
    private string companyName = string.Empty;

    [ObservableProperty]
    private string address1 = string.Empty;

    [ObservableProperty]
    private string address2 = string.Empty;

    [ObservableProperty]
    private string address3 = string.Empty;

    [ObservableProperty]
    private string postalCode = string.Empty;

    [ObservableProperty]
    private string formCreator = string.Empty;

    [ObservableProperty]
    private string productionManager = string.Empty;

    [ObservableProperty]
    private string manager = string.Empty;

    [ObservableProperty]
    private string logoPath = string.Empty;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string statusMessage = "Ready.";

    [ObservableProperty]
    private Brush statusBrush = Brushes.SeaGreen;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string databaseStatus = "Checking database...";

    [ObservableProperty]
    private double previewScalePercent = 100;

    [ObservableProperty]
    private double previewLogoScalePercent = 100;

    [ObservableProperty]
    private double previewTitleFontSize = 25;

    [ObservableProperty]
    private double previewToBoxWidth = 420;

    [ObservableProperty]
    private double previewItemsRowHeight = 34;

    [ObservableProperty]
    private double previewSignatureRowHeight = 40;

    [ObservableProperty]
    private string previewPaperBackgroundColor = ReportingColorDefaults.PaperBackground;

    [ObservableProperty]
    private string previewTitleTextColor = ReportingColorDefaults.TitleText;

    [ObservableProperty]
    private string previewBodyTextColor = ReportingColorDefaults.BodyText;

    [ObservableProperty]
    private string previewTableHeaderBackgroundColor = ReportingColorDefaults.TableHeaderBackground;

    [ObservableProperty]
    private string previewTableHeaderTextColor = ReportingColorDefaults.TableHeaderText;

    [ObservableProperty]
    private string previewTableRowPrimaryColor = ReportingColorDefaults.TableRowPrimary;

    [ObservableProperty]
    private string previewTableRowAlternateColor = ReportingColorDefaults.TableRowAlternate;

    [ObservableProperty]
    private string previewTableBorderColor = ReportingColorDefaults.TableBorder;

    [ObservableProperty]
    private string previewSignatureBackgroundColor = ReportingColorDefaults.SignatureBackground;

    public string AppVersion { get; } = $"v{Assembly.GetExecutingAssembly().GetName().Version}";

    public string ConnectionInfo => $"{(configuration.Database.UseRemoteServer ? "Remote" : "Local")} | " +
                                    $"{configuration.Database.Host}:{configuration.Database.Port} | " +
                                    $"DB {configuration.Database.Database} | User {configuration.Database.Username}";

    public string ResolvedLogoPath => !string.IsNullOrWhiteSpace(LogoPath) && File.Exists(LogoPath)
        ? LogoPath
        : environment.DefaultLogoPath;

    partial void OnLogoPathChanged(string value)
    {
        OnPropertyChanged(nameof(ResolvedLogoPath));
    }

    partial void OnPreviewScalePercentChanged(double value)
    {
        OnPropertyChanged(nameof(PreviewScaleFactor));
    }

    partial void OnPreviewLogoScalePercentChanged(double value)
    {
        OnPropertyChanged(nameof(PreviewLogoWidth));
        OnPropertyChanged(nameof(PreviewLogoHeight));
    }

    partial void OnSearchTextChanged(string value)
    {
        if (initialized)
        {
            _ = LoadSavedOrdersAsync();
        }
    }

    partial void OnStatusMessageChanged(string value)
    {
        StatusBrush = value.StartsWith("Error:", StringComparison.OrdinalIgnoreCase)
            ? Brushes.IndianRed
            : Brushes.SeaGreen;
    }

    public double PreviewScaleFactor => PreviewScalePercent / 100d;

    public double PreviewLogoWidth => 200d * (PreviewLogoScalePercent / 100d);

    public double PreviewLogoHeight => 72d * (PreviewLogoScalePercent / 100d);

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (initialized)
        {
            return;
        }

        var migration = await migrationService.GetCurrentMigrationAsync(cancellationToken);
        DatabaseStatus = string.IsNullOrWhiteSpace(migration)
            ? "Schema: not migrated"
            : $"Schema: {migration}";

        ApplyReportingLayoutFromConfiguration();
        await LoadCompanySettingsAsync(cancellationToken);
        CreateDraft(setGeneratedFormNo: true);
        await LoadSavedOrdersAsync(cancellationToken);
        initialized = true;
    }

    [RelayCommand]
    private void NewDraft()
    {
        CreateDraft(setGeneratedFormNo: false);
        StatusMessage = "Draft cleared.";
    }

    [RelayCommand]
    private void NewForm()
    {
        CreateDraft(setGeneratedFormNo: true);
        StatusMessage = "New form created.";
    }

    [RelayCommand]
    private void AddRow()
    {
        AddRowInternal(showStatusMessage: true);
    }

    private bool CanRemoveRow() => SelectedItem is not null;

    [RelayCommand(CanExecute = nameof(CanRemoveRow))]
    private void RemoveRow()
    {
        if (SelectedItem is null)
        {
            return;
        }

        Items.Remove(SelectedItem);
        RenumberItems();
        StatusMessage = "Selected item removed.";
    }

    [RelayCommand]
    private void ClearItems()
    {
        if (!dialogService.Confirm("Clear all items from the current draft?"))
        {
            return;
        }

        Items.Clear();
        AddRowInternal(showStatusMessage: false);
        StatusMessage = "Items cleared.";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        await SaveInternalAsync(saveAsNew: false);
    }

    [RelayCommand]
    private async Task SaveAsNewAsync()
    {
        await SaveInternalAsync(saveAsNew: true);
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (!TryBuildOrder(out var order, out var validationMessage))
        {
            SetStatusError(validationMessage);
            return;
        }

        if (companySettings is null)
        {
            await LoadCompanySettingsAsync();
        }

        var effectiveSettings = companySettings ?? new CompanySettings();
        var approved = dialogService.ShowReportPreviewDialog(order, effectiveSettings);
        if (!approved)
        {
            StatusMessage = "Export canceled.";
            return;
        }

        var suggestedFileName = BuildExportFileName(order.FormNo, DateTime.Today);
        var savePath = dialogService.PickPdfSavePath(suggestedFileName, configuration.Reporting.DefaultExportDirectory);
        if (string.IsNullOrWhiteSpace(savePath))
        {
            StatusMessage = "Export canceled.";
            return;
        }

        var result = await pdfReportService.ExportToFileAsync(
            order,
            effectiveSettings,
            savePath,
            CancellationToken.None);

        if (!result.IsSuccess || string.IsNullOrWhiteSpace(result.Value))
        {
            SetStatusError(result.Message);
            return;
        }

        SetStatusInfo($"PDF exported ({GetReportingThemeLabel()}) to {result.Value}");
    }

    [RelayCommand]
    private async Task RefreshSavedAsync()
    {
        await LoadSavedOrdersAsync();
    }

    [RelayCommand]
    private async Task OpenAsync(PurchaseOrderListItem? row)
    {
        if (row is null)
        {
            return;
        }

        var order = await purchaseOrderService.GetByIdAsync(row.Id, CancellationToken.None);
        if (order is null)
        {
            SetStatusError("The selected PO could not be found.");
            return;
        }

        LoadOrder(order);
        StatusMessage = $"Loaded {order.FormNo}.";
    }

    [RelayCommand]
    private async Task ExportSavedAsync(PurchaseOrderListItem? row)
    {
        if (row is null)
        {
            return;
        }

        var order = await purchaseOrderService.GetByIdAsync(row.Id, CancellationToken.None);
        if (order is null)
        {
            SetStatusError("The selected PO could not be found.");
            return;
        }

        if (companySettings is null)
        {
            await LoadCompanySettingsAsync();
        }

        var effectiveSettings = companySettings ?? new CompanySettings();
        var approved = dialogService.ShowReportPreviewDialog(order, effectiveSettings);
        if (!approved)
        {
            StatusMessage = "Export canceled.";
            return;
        }

        var suggestedFileName = BuildExportFileName(order.FormNo, DateTime.Today);
        var savePath = dialogService.PickPdfSavePath(suggestedFileName, configuration.Reporting.DefaultExportDirectory);
        if (string.IsNullOrWhiteSpace(savePath))
        {
            StatusMessage = "Export canceled.";
            return;
        }

        var result = await pdfReportService.ExportToFileAsync(
            order,
            effectiveSettings,
            savePath,
            CancellationToken.None);

        if (result.IsSuccess && !string.IsNullOrWhiteSpace(result.Value))
        {
            SetStatusInfo($"PDF exported ({GetReportingThemeLabel()}): {Path.GetFileName(result.Value)}");
            return;
        }

        SetStatusError(result.Message);
    }

    [RelayCommand]
    private async Task DeleteAsync(PurchaseOrderListItem? row)
    {
        if (row is null)
        {
            return;
        }

        if (!dialogService.Confirm($"Delete PO '{row.FormNo}'?"))
        {
            return;
        }

        var result = await purchaseOrderService.DeleteAsync(row.Id, CancellationToken.None);
        if (!result.IsSuccess)
        {
            SetStatusError(result.Message);
            return;
        }

        if (currentOrderId == row.Id)
        {
            CreateDraft(setGeneratedFormNo: true);
        }

        await LoadSavedOrdersAsync();
        SetStatusInfo($"Deleted {row.FormNo}.");
    }

    [RelayCommand]
    private async Task OpenCompanySettingsAsync()
    {
        if (companySettings is null)
        {
            await LoadCompanySettingsAsync();
        }

        if (!string.IsNullOrWhiteSpace(companySettings?.AdminPinHash) && !dialogService.PromptForAdminPin())
        {
            return;
        }

        var saved = dialogService.ShowCompanySettingsDialog();
        if (!saved)
        {
            return;
        }

        await LoadCompanySettingsAsync();

        if (currentOrderId == Guid.Empty)
        {
            ApplyCompanyDefaults();
        }

        StatusMessage = "Setting updated.";
    }

    [RelayCommand]
    private void OpenReportAdjust()
    {
        var saved = dialogService.ShowReportAdjustDialog();
        if (!saved)
        {
            return;
        }

        ApplyReportingLayoutFromConfiguration();
        StatusMessage = "Report layout updated.";
    }

    [RelayCommand]
    private async Task OpenSavedOrdersAsync()
    {
        await LoadSavedOrdersAsync();
        dialogService.ShowSavedOrdersDialog();
    }

    [RelayCommand]
    private async Task BackupAsync()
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
            SetStatusError("Invalid backup path.");
            return;
        }

        var result = await backupRestoreService.BackupAsync(outputDirectory, CancellationToken.None);

        if (!result.IsSuccess || string.IsNullOrWhiteSpace(result.Value))
        {
            SetStatusError(result.Message);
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
            catch (Exception exception)
            {
                SetStatusError($"Backup created but failed to move to selected file: {exception.Message}");
                return;
            }
        }

        SetStatusInfo($"Backup created: {actualPath}");
    }

    [RelayCommand]
    private async Task RestoreAsync()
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

        var result = await backupRestoreService.RestoreAsync(backupFile, CancellationToken.None);

        if (!result.IsSuccess)
        {
            SetStatusError(result.Message);
            return;
        }

        await LoadSavedOrdersAsync();
        SetStatusInfo("Restore completed.");
    }

    private async Task SaveInternalAsync(bool saveAsNew)
    {
        if (!TryBuildOrder(out var order, out var validationMessage))
        {
            SetStatusError(validationMessage);
            return;
        }

        IsBusy = true;

        try
        {
            var result = await purchaseOrderService.SaveAsync(order, saveAsNew, CancellationToken.None);
            if (!result.IsSuccess || result.Value is null)
            {
                SetStatusError(result.Message);
                return;
            }

            LoadOrder(result.Value);
            await LoadSavedOrdersAsync();
            SetStatusInfo(saveAsNew ? "Saved as new PO." : "PO saved.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed saving purchase order.");
            SetStatusError("Unexpected error while saving purchase order.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool TryBuildOrder(out PurchaseOrder order, out string validationMessage)
    {
        order = new PurchaseOrder();

        if (string.IsNullOrWhiteSpace(FormNo))
        {
            validationMessage = "Form No is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(ToName))
        {
            validationMessage = "To is required.";
            return false;
        }

        if (Items.Count == 0)
        {
            validationMessage = "At least one item is required.";
            return false;
        }

        if (Items.Any(x => string.IsNullOrWhiteSpace(x.ItemName)))
        {
            validationMessage = "Every item row must have Item name.";
            return false;
        }

        if (Items.Any(x => x.Qty < 1))
        {
            validationMessage = "Qty must be greater than or equal to 1.";
            return false;
        }

        if (Items.Any(x => string.IsNullOrWhiteSpace(x.Unit)))
        {
            validationMessage = "Unit is required for all rows.";
            return false;
        }

        var id = currentOrderId == Guid.Empty ? Guid.NewGuid() : currentOrderId;
        order = new PurchaseOrder
        {
            Id = id,
            FormNo = FormNo,
            PoDate = DateOnly.FromDateTime(PoDate.Date),
            ToName = ToName,
            CompanyName = CompanyName,
            Address1 = Address1,
            Address2 = Address2,
            Address3 = Address3,
            PostalCode = PostalCode,
            FormCreator = FormCreator,
            ProductionManager = ProductionManager,
            Manager = Manager,
            Items = Items.Select(x => x.ToEntity(id)).ToList()
        };

        validationMessage = string.Empty;
        return true;
    }

    private async Task LoadSavedOrdersAsync(CancellationToken cancellationToken = default)
    {
        await searchGate.WaitAsync(cancellationToken);

        try
        {
            var rows = await purchaseOrderService.SearchAsync(SearchText, cancellationToken);

            SavedOrders.Clear();
            foreach (var row in rows)
            {
                SavedOrders.Add(row);
            }
        }
        finally
        {
            searchGate.Release();
        }
    }

    private async Task LoadCompanySettingsAsync(CancellationToken cancellationToken = default)
    {
        companySettings = await companySettingsService.GetAsync(cancellationToken);

        var units = companySettings.GetUnits();
        if (units.Count == 0)
        {
            units = DefaultValues.DefaultUnits;
        }

        var managers = companySettings.GetManagers();
        if (managers.Count == 0)
        {
            managers = DefaultValues.DefaultManagers;
        }

        Units.Clear();
        foreach (var unit in units)
        {
            Units.Add(unit);
        }

        Managers.Clear();
        foreach (var m in managers)
        {
            Managers.Add(m);
        }

        EnsureManagerOptionExists(FormCreator);
        EnsureManagerOptionExists(ProductionManager);
        EnsureManagerOptionExists(Manager);

        LogoPath = companySettings.LogoPath ?? environment.DefaultLogoPath;
    }

    private void CreateDraft(bool setGeneratedFormNo)
    {
        currentOrderId = Guid.Empty;

        PoDate = DateTime.Today;
        ToName = string.Empty;

        ApplyCompanyDefaults();

        FormNo = setGeneratedFormNo ? GenerateFormNo() : string.Empty;

        Items.Clear();
        AddRowInternal(showStatusMessage: false);
    }

    private void ApplyCompanyDefaults()
    {
        CompanyName = companySettings?.CompanyName ?? DefaultValues.CompanyName;
        Address1 = companySettings?.Address1 ?? DefaultValues.Address1;
        Address2 = companySettings?.Address2 ?? DefaultValues.Address2;
        Address3 = companySettings?.Address3 ?? DefaultValues.Address3;
        PostalCode = companySettings?.PostalCode ?? DefaultValues.PostalCode;
        FormCreator = companySettings?.DefaultFormCreator ?? DefaultValues.DefaultManagers[0];
        ProductionManager = companySettings?.DefaultProductionManager ?? DefaultValues.DefaultManagers[1];
        Manager = companySettings?.DefaultManager ?? DefaultValues.DefaultManagers[2];
        LogoPath = companySettings?.LogoPath ?? environment.DefaultLogoPath;
    }

    private string GenerateFormNo()
    {
        return $"PO-{DateTime.Now:yyyyMMdd-HHmmss}";
    }

    private void LoadOrder(PurchaseOrder order)
    {
        currentOrderId = order.Id;

        FormNo = order.FormNo;
        PoDate = order.PoDate.ToDateTime(TimeOnly.MinValue);
        ToName = order.ToName;
        CompanyName = order.CompanyName;
        Address1 = order.Address1;
        Address2 = order.Address2;
        Address3 = order.Address3;
        PostalCode = order.PostalCode;
        FormCreator = order.FormCreator;
        ProductionManager = order.ProductionManager;
        Manager = order.Manager;

        Items.Clear();

        foreach (var item in order.Items.OrderBy(x => x.LineNo))
        {
            Items.Add(PurchaseOrderItemRowViewModel.FromEntity(item));
        }

        if (Items.Count == 0)
        {
            AddRowInternal(showStatusMessage: false);
        }
    }

    private void RenumberItems()
    {
        for (var i = 0; i < Items.Count; i++)
        {
            Items[i].LineNo = i + 1;
        }
    }

    private void AddRowInternal(bool showStatusMessage)
    {
        Items.Add(new PurchaseOrderItemRowViewModel
        {
            Id = Guid.NewGuid(),
            LineNo = Items.Count + 1,
            Qty = 1,
            Unit = string.Empty
        });

        if (showStatusMessage)
        {
            StatusMessage = "Item row added.";
        }
    }

    private void ApplyReportingLayoutFromConfiguration()
    {
        PreviewScalePercent = Clamp(configuration.Reporting.PreviewScalePercent, 70, 140);
        PreviewLogoScalePercent = Clamp(configuration.Reporting.LogoScalePercent, 50, 180);
        PreviewTitleFontSize = Clamp(configuration.Reporting.TitleFontSize, 18, 34);
        PreviewToBoxWidth = Clamp(configuration.Reporting.ToBoxWidth, 300, 600);
        PreviewItemsRowHeight = Clamp(configuration.Reporting.ItemsRowHeight, 24, 52);
        PreviewSignatureRowHeight = Clamp(configuration.Reporting.SignatureRowHeight, 28, 70);
        PreviewPaperBackgroundColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.PaperBackgroundColor,
            ReportingColorDefaults.PaperBackground);
        PreviewTitleTextColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.TitleTextColor,
            ReportingColorDefaults.TitleText);
        PreviewBodyTextColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.BodyTextColor,
            ReportingColorDefaults.BodyText);
        PreviewTableHeaderBackgroundColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.TableHeaderBackgroundColor,
            ReportingColorDefaults.TableHeaderBackground);
        PreviewTableHeaderTextColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.TableHeaderTextColor,
            ReportingColorDefaults.TableHeaderText);
        PreviewTableRowPrimaryColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.TableRowPrimaryColor,
            ReportingColorDefaults.TableRowPrimary);
        PreviewTableRowAlternateColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.TableRowAlternateColor,
            ReportingColorDefaults.TableRowAlternate);
        PreviewTableBorderColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.TableBorderColor,
            ReportingColorDefaults.TableBorder);
        PreviewSignatureBackgroundColor = ReportingColorDefaults.NormalizeHex(
            configuration.Reporting.SignatureBackgroundColor,
            ReportingColorDefaults.SignatureBackground);
    }

    private static double Clamp(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return min;
        }

        return Math.Max(min, Math.Min(max, value));
    }

    private static string BuildExportFileName(string formNo, DateTime date)
    {
        var safeFormNo = string.Join(
            "_",
            formNo.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        if (string.IsNullOrWhiteSpace(safeFormNo))
        {
            safeFormNo = "PO";
        }

        return $"PO_{safeFormNo}_{date:yyyy-MM-dd}.pdf";
    }

    private void SetStatusInfo(string message)
    {
        StatusMessage = message;
    }

    private void SetStatusError(string message)
    {
        StatusMessage = $"Error: {message}";
    }

    private string GetReportingThemeLabel()
    {
        var key = configuration.Reporting.ThemePresetKey?.Trim().ToLowerInvariant();
        return key switch
        {
            "simple" => "Simple Clean",
            "classic" => "Classic Navy",
            "royal" => "Royal Blue",
            "emerald" => "Emerald",
            "mono" => "Mono Gray",
            "warm" => "Warm Ivory",
            "midnight" => "Midnight Pro",
            "sunset" => "Sunset Copper",
            "arctic" => "Arctic Ice",
            "forest" => "Forest Gold",
            _ => "Custom"
        };
    }

    private void EnsureManagerOptionExists(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var candidate = value.Trim();
        if (Managers.Any(x => string.Equals(x, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        Managers.Add(candidate);
    }
}
