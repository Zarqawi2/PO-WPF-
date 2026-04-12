using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExcelDataReader;
using Microsoft.Extensions.Logging;
using Microsoft.VisualBasic.FileIO;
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
    private const int AutoSaveDelayMs = 1200;
    private static readonly TimeSpan AutoBackupInterval = TimeSpan.FromHours(24);
    private static readonly TimeSpan AutoBackupCheckInterval = TimeSpan.FromMinutes(15);
    private const int MaxImportRows = 2000;
    private const long MaxImportFileBytes = 8 * 1024 * 1024;
    private const int ImportReadTimeoutSeconds = 25;
    private const int MaxImportColumns = 32;
    private const int MaxTrailingBlankRowsInExcel = 250;
    private const int MaxLeadingBlankRowsInExcel = 250;
    private const int MaxScannedExcelRows = MaxImportRows + 1200;

    private static readonly object excelEncodingLock = new();

    private static bool excelEncodingRegistered;

    private static readonly HashSet<string> AutoSaveTrackedRowProperties =
    [
        nameof(PurchaseOrderItemRowViewModel.ModelNo),
        nameof(PurchaseOrderItemRowViewModel.ItemName),
        nameof(PurchaseOrderItemRowViewModel.Qty),
        nameof(PurchaseOrderItemRowViewModel.Unit),
        nameof(PurchaseOrderItemRowViewModel.PlanNumber)
    ];

    private static readonly Dictionary<string, string> HeaderFieldLabels = new(StringComparer.Ordinal)
    {
        [nameof(ToName)] = "To",
        [nameof(FormNo)] = "Form No",
        [nameof(PoDate)] = "Date",
        [nameof(CompanyName)] = "Company Name",
        [nameof(Address1)] = "Address 1",
        [nameof(Address2)] = "Address 2",
        [nameof(Address3)] = "Address 3",
        [nameof(PostalCode)] = "Postal Code",
        [nameof(FormCreator)] = "Form Creator",
        [nameof(ProductionManager)] = "Production Manager",
        [nameof(SecondProductionManager)] = "Production Manager 2",
        [nameof(Manager)] = "Manager",
        [nameof(FormStatus)] = "Status"
    };

    private static readonly Dictionary<string, string> ItemFieldLabels = new(StringComparer.Ordinal)
    {
        [nameof(PurchaseOrderItemRowViewModel.ModelNo)] = "No (Model)",
        [nameof(PurchaseOrderItemRowViewModel.ItemName)] = "Item",
        [nameof(PurchaseOrderItemRowViewModel.Qty)] = "Qty",
        [nameof(PurchaseOrderItemRowViewModel.Unit)] = "Unit",
        [nameof(PurchaseOrderItemRowViewModel.PlanNumber)] = "Plan Number"
    };

    private readonly record struct ValueChange(string OldValue, string NewValue);

    private readonly record struct ItemRowSnapshot(
        string ModelNo,
        string ItemName,
        int Qty,
        string Unit,
        string PlanNumber);

    private static readonly Dictionary<string, string> ImportHeaderAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["item"] = "item",
        ["itemname"] = "item",
        ["description"] = "item",
        ["product"] = "item",
        ["productname"] = "item",
        ["name"] = "item",
        ["model"] = "model",
        ["modelno"] = "model",
        ["nomodel"] = "model",
        ["no"] = "model",
        ["code"] = "model",
        ["sku"] = "model",
        ["internalreference"] = "model",
        ["defaultcode"] = "model",
        ["qty"] = "qty",
        ["quantity"] = "qty",
        ["qtyno"] = "qty",
        ["demand"] = "qty",
        ["unit"] = "unit",
        ["uom"] = "unit",
        ["uomname"] = "unit",
        ["measure"] = "unit",
        ["plannumber"] = "plan",
        ["plan"] = "plan",
        ["planno"] = "plan"
    };

    private readonly SemaphoreSlim searchGate = new(1, 1);

    private CompanySettings? companySettings;

    private Guid currentOrderId;

    private bool initialized;

    private bool isFormNoConflictCheckRunning;

    private bool autoSaveHooksAttached;

    private bool suppressAutoSave;

    private bool autoSaveInProgress;

    private bool autoSaveRequestedWhileSaving;

    private CancellationTokenSource? autoSaveDelayCts;

    private bool suppressChangeTracking;

    private readonly Dictionary<string, string> baselineHeaderValues = new(StringComparer.Ordinal);

    private readonly Dictionary<Guid, ItemRowSnapshot> baselineRowValues = [];

    private readonly Dictionary<string, ValueChange> pendingHeaderValueChanges = new(StringComparer.Ordinal);

    private readonly Dictionary<Guid, Dictionary<string, ValueChange>> pendingRowValueChanges = [];

    private readonly HashSet<Guid> pendingAddedRowIds = [];

    private int pendingRowsAddedCount;

    private int pendingRowsRemovedCount;

    private int pendingRowsMovedCount;

    private int pendingRowsImportedCount;

    private bool pendingImportReplacedExistingRows;

    private DispatcherTimer? footerClockTimer;
    private DispatcherTimer? autoBackupTimer;
    private readonly SemaphoreSlim autoBackupGate = new(1, 1);

    private readonly record struct ImportColumnMap(
        int ItemIndex,
        int ModelIndex,
        int QtyIndex,
        int UnitIndex,
        int PlanIndex);

    private sealed class ImportItemsResult
    {
        public List<PurchaseOrderItemRowViewModel> Rows { get; } = [];

        public List<string> Errors { get; } = [];

        public int SkippedBlankRows { get; set; }

        public int DefaultedUnitRows { get; set; }

        public bool HasErrors => Errors.Count > 0;
    }

    public ObservableCollection<PurchaseOrderItemRowViewModel> Items { get; } = [];

    public ObservableCollection<PurchaseOrderListItem> SavedOrders { get; } = [];

    public ObservableCollection<string> Units { get; } = [];

    public ObservableCollection<string> Managers { get; } = [];

    public ObservableCollection<string> FormStatuses { get; } = new(PurchaseOrderStatuses.All);

    [ObservableProperty]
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
    private string secondProductionManager = string.Empty;

    [ObservableProperty]
    private string manager = string.Empty;

    [ObservableProperty]
    private string formStatus = PurchaseOrderStatuses.InProgress;

    [ObservableProperty]
    private string logoPath = string.Empty;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string statusMessage = "Ready.";

    [ObservableProperty]
    private Brush statusBrush = Brushes.SeaGreen;

    [ObservableProperty]
    private bool isStatusError;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string databaseStatus = "Checking database...";

    [ObservableProperty]
    private string lastSavedAtText = "Last save: --";

    [ObservableProperty]
    private string autoBackupStatusText = "Auto backup 24h | Last: --";

    [ObservableProperty]
    private string autoBackupFolderText = "Folder: --";

    [ObservableProperty]
    private string autoBackupLatestFileText = "Latest: --";

    [ObservableProperty]
    private string currentTimeText = DateTime.Now.ToString("hh:mm:ss tt");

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

    public string FooterReservedText { get; } = "All reserved by BARHAM";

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

    partial void OnToNameChanged(string value)
    {
        TrackHeaderFieldChange(nameof(ToName));
        ScheduleAutoSave();
    }

    partial void OnFormNoChanged(string value)
    {
        TrackHeaderFieldChange(nameof(FormNo));
        ScheduleAutoSave();
    }

    partial void OnPoDateChanged(DateTime value)
    {
        TrackHeaderFieldChange(nameof(PoDate));
        ScheduleAutoSave();
    }

    partial void OnCompanyNameChanged(string value)
    {
        TrackHeaderFieldChange(nameof(CompanyName));
        ScheduleAutoSave();
    }

    partial void OnAddress1Changed(string value)
    {
        TrackHeaderFieldChange(nameof(Address1));
        ScheduleAutoSave();
    }

    partial void OnAddress2Changed(string value)
    {
        TrackHeaderFieldChange(nameof(Address2));
        ScheduleAutoSave();
    }

    partial void OnAddress3Changed(string value)
    {
        TrackHeaderFieldChange(nameof(Address3));
        ScheduleAutoSave();
    }

    partial void OnPostalCodeChanged(string value)
    {
        TrackHeaderFieldChange(nameof(PostalCode));
        ScheduleAutoSave();
    }

    partial void OnFormCreatorChanged(string value)
    {
        TrackHeaderFieldChange(nameof(FormCreator));
        ScheduleAutoSave();
    }

    partial void OnProductionManagerChanged(string value)
    {
        TrackHeaderFieldChange(nameof(ProductionManager));
        ScheduleAutoSave();
    }

    partial void OnSecondProductionManagerChanged(string value)
    {
        TrackHeaderFieldChange(nameof(SecondProductionManager));
        ScheduleAutoSave();
    }

    partial void OnManagerChanged(string value)
    {
        TrackHeaderFieldChange(nameof(Manager));
        ScheduleAutoSave();
    }

    partial void OnFormStatusChanged(string value)
    {
        TrackHeaderFieldChange(nameof(FormStatus));
        ScheduleAutoSave();
    }

    partial void OnStatusMessageChanged(string value)
    {
        var isError = value.StartsWith("Error:", StringComparison.OrdinalIgnoreCase);
        StatusBrush = isError ? Brushes.Firebrick : Brushes.SeaGreen;
        IsStatusError = isError;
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

        suppressAutoSave = true;
        EnsureAutoSaveHooks();
        StartFooterClock();
        StartAutoBackupScheduler();
        RefreshAutoBackupStateFromConfiguration();

        try
        {
            var migration = await migrationService.GetCurrentMigrationAsync(cancellationToken);
            DatabaseStatus = string.IsNullOrWhiteSpace(migration)
                ? "Schema: not migrated"
                : $"Schema: {migration}";

            ApplyReportingLayoutFromConfiguration();
            await LoadCompanySettingsAsync(cancellationToken);

            var recentOrder = await purchaseOrderService.GetMostRecentAsync(cancellationToken);
            if (recentOrder is not null)
            {
                LoadOrder(recentOrder);
                SetStatusInfo($"Loaded recent PO {recentOrder.FormNo}.");
            }
            else
            {
                await CreateDraftAsync(
                    setGeneratedFormNo: true,
                    cancellationToken: cancellationToken);
            }

            await LoadSavedOrdersAsync(cancellationToken);
            initialized = true;
        }
        finally
        {
            suppressAutoSave = false;
        }
    }

    public async Task CheckFormNoConflictAsync(CancellationToken cancellationToken = default)
    {
        if (isFormNoConflictCheckRunning)
        {
            return;
        }

        var candidate = FormNo?.Trim();
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return;
        }

        try
        {
            isFormNoConflictCheckRunning = true;

            if (!string.Equals(candidate, FormNo, StringComparison.Ordinal))
            {
                FormNo = candidate;
            }

            var existing = await purchaseOrderService.GetByFormNoAsync(candidate, cancellationToken);
            if (existing is null)
            {
                return;
            }

            if (currentOrderId != Guid.Empty && existing.Id == currentOrderId)
            {
                return;
            }

            var loadExisting = dialogService.ResolveFormNoConflict(candidate);
            if (loadExisting)
            {
                LoadOrder(existing);
                SetStatusInfo($"Loaded existing PO {existing.FormNo}.");
                return;
            }

            FormNo = await GenerateFormNoAsync(candidate, cancellationToken);
            SetStatusInfo($"New unique Form No assigned: {FormNo}.");
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed checking Form No conflict.");
            SetStatusError("Unable to check Form No right now. Please try again.");
        }
        finally
        {
            isFormNoConflictCheckRunning = false;
        }
    }

    [RelayCommand]
    private async Task NewDraft()
    {
        await CreateDraftAsync(
            setGeneratedFormNo: false,
            cancellationToken: CancellationToken.None);
        StatusMessage = "Draft cleared.";
    }

    [RelayCommand]
    private async Task NewForm()
    {
        await CreateDraftAsync(
            setGeneratedFormNo: true,
            cancellationToken: CancellationToken.None);
        StatusMessage = "New form created.";
    }

    [RelayCommand]
    private void AddRow()
    {
        AddRowInternal(showStatusMessage: true);
    }

    [RelayCommand]
    private async Task ImportItems()
    {
        var filePath = dialogService.PickItemsImportFile();
        if (string.IsNullOrWhiteSpace(filePath))
        {
            StatusMessage = "Import canceled.";
            return;
        }

        if (!File.Exists(filePath))
        {
            SetStatusError("Import file was not found.");
            return;
        }

        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length > MaxImportFileBytes)
        {
            SetStatusError("Import file is too large. Please reduce it or export as CSV.");
            return;
        }

        ImportItemsResult importResult;
        var defaultUnit = ResolveDefaultUnit();
        IsBusy = true;
        SetStatusInfo("Reading import file...");
        await Task.Yield();
        logger.LogInformation("Import started for file {FilePath} ({FileSizeBytes} bytes).", filePath, fileInfo.Length);

        try
        {
            var importTask = Task.Factory.StartNew(
                () => LoadItemsFromImportFile(filePath, defaultUnit),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);

            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(ImportReadTimeoutSeconds));
            var completed = await Task.WhenAny(importTask, timeoutTask);
            if (completed != importTask)
            {
                _ = importTask.ContinueWith(
                    task =>
                    {
                        if (task.Exception is not null)
                        {
                            logger.LogWarning(task.Exception, "Import background task faulted after timeout for file {FilePath}.", filePath);
                        }
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted,
                    TaskScheduler.Default);

                logger.LogWarning(
                    "Import timed out after {TimeoutSeconds} seconds for file {FilePath}.",
                    ImportReadTimeoutSeconds,
                    filePath);
                SetStatusError("Import timed out. Please try CSV or a smaller/cleaner Excel file.");
                return;
            }

            importResult = await importTask;
            logger.LogInformation("Import parsed successfully for file {FilePath}. Rows: {RowCount}.", filePath, importResult.Rows.Count);
        }
        catch (NotSupportedException exception)
        {
            logger.LogWarning(exception, "Import unsupported file type for {FilePath}.", filePath);
            SetStatusError(exception.Message);
            return;
        }
        catch (InvalidDataException exception)
        {
            logger.LogWarning(exception, "Import invalid data for {FilePath}.", filePath);
            SetStatusError(exception.Message);
            return;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed importing items from file {FilePath}.", filePath);
            SetStatusError("Import failed. Check file format and try again.");
            return;
        }
        finally
        {
            IsBusy = false;
        }

        if (importResult.HasErrors)
        {
            var displayedErrors = importResult.Errors.Take(8).Select(x => $"- {x}");
            var errorDetails = string.Join(Environment.NewLine, displayedErrors);
            if (importResult.Errors.Count > 8)
            {
                var remainingIssues = importResult.Errors.Count - 8;
                errorDetails += Environment.NewLine + $"- ...and {FormatCountNoun(remainingIssues, "more issue", "more issues")}.";
            }

            dialogService.ShowError(
                $"Import validation failed:{Environment.NewLine}{errorDetails}",
                "Import Items");
            SetStatusError($"Import failed. {FormatCountNoun(importResult.Errors.Count, "data issue", "data issues")} found.");
            return;
        }

        var importedRows = importResult.Rows;
        if (importedRows.Count == 0)
        {
            SetStatusError("No valid item rows found in the selected file.");
            return;
        }

        var hasExistingRows = Items.Any(x => !IsPlaceholderRow(x));
        var previewSummary = BuildImportPreviewSummary(filePath, importResult, hasExistingRows);
        IReadOnlyList<PurchaseOrderItemRowViewModel>? selectedRows;
        try
        {
            selectedRows = dialogService.ShowImportPreviewDialog(importedRows, previewSummary);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Import preview dialog failed for file {FilePath}.", filePath);
            selectedRows = importedRows;
            dialogService.ShowInfo(
                "Preview window could not be shown. Imported all valid rows directly.",
                "Import Items");
        }

        if (selectedRows is null || selectedRows.Count == 0)
        {
            StatusMessage = "Import canceled.";
            return;
        }

        importedRows = selectedRows.ToList();

        var mergeChoice = ImportMergeChoice.ReplaceExisting;
        if (hasExistingRows)
        {
            mergeChoice = dialogService.ChooseImportMergeChoice(
                existingRowsCount: Items.Count(x => !IsPlaceholderRow(x)),
                importingRowsCount: importedRows.Count);

            if (mergeChoice == ImportMergeChoice.Cancel)
            {
                StatusMessage = "Import canceled.";
                return;
            }
        }

        var skippedDuplicateItems = new List<string>();
        var existingRowsBeforeImport = Items.Count(x => !IsPlaceholderRow(x));
        if (mergeChoice == ImportMergeChoice.AppendToExisting)
        {
            var existingItemNames = new HashSet<string>(
                Items
                    .Where(x => !IsPlaceholderRow(x))
                    .Select(x => x.ItemName?.Trim())
                    .Where(x => !string.IsNullOrWhiteSpace(x))!
                    .Select(x => x!),
                StringComparer.OrdinalIgnoreCase);

            var appendableRows = new List<PurchaseOrderItemRowViewModel>(importedRows.Count);
            foreach (var row in importedRows)
            {
                var itemNameKey = row.ItemName?.Trim();
                if (!string.IsNullOrWhiteSpace(itemNameKey) && existingItemNames.Contains(itemNameKey))
                {
                    skippedDuplicateItems.Add(itemNameKey);
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(itemNameKey))
                {
                    existingItemNames.Add(itemNameKey);
                }

                appendableRows.Add(row);
            }

            importedRows = appendableRows;

            if (importedRows.Count == 0)
            {
                SetStatusError("No rows appended. All selected imported items already exist in this form.");
                if (skippedDuplicateItems.Count > 0)
                {
                    var examples = string.Join(", ", skippedDuplicateItems.Distinct(StringComparer.OrdinalIgnoreCase).Take(5));
                    dialogService.ShowInfo(
                        $"Skipped duplicates by item name ({FormatCountNoun(skippedDuplicateItems.Count, "row", "rows")}). Examples: {examples}",
                        "Import Items");
                }
                return;
            }
        }

        suppressAutoSave = true;
        var previousSuppressTracking = suppressChangeTracking;
        suppressChangeTracking = true;
        try
        {
            if (mergeChoice == ImportMergeChoice.ReplaceExisting)
            {
                Items.Clear();
            }

            var startLineNo = Items.Count + 1;
            for (var i = 0; i < importedRows.Count; i++)
            {
                importedRows[i].LineNo = startLineNo + i;
                EnsureUnitOptionExists(importedRows[i].Unit);
                Items.Add(importedRows[i]);
            }

            SelectedItem = Items.FirstOrDefault();
        }
        finally
        {
            suppressChangeTracking = previousSuppressTracking;
            suppressAutoSave = false;
        }

        if (mergeChoice == ImportMergeChoice.ReplaceExisting && existingRowsBeforeImport > 0)
        {
            TrackRowsRemoved(existingRowsBeforeImport);
            pendingRowValueChanges.Clear();
            baselineRowValues.Clear();
        }

        if (mergeChoice == ImportMergeChoice.AppendToExisting)
        {
            TrackRowsAdded(importedRows.Count);
        }

        foreach (var importedRow in importedRows)
        {
            RegisterRowBaseline(importedRow);
        }

        TrackRowsImported(importedRows.Count, mergeChoice == ImportMergeChoice.ReplaceExisting);

        var statusParts = new List<string>
        {
            mergeChoice == ImportMergeChoice.AppendToExisting
                ? $"Appended {FormatCountNoun(importedRows.Count, "item row", "item rows")} from {Path.GetFileName(filePath)}."
                : $"Imported {FormatCountNoun(importedRows.Count, "item row", "item rows")} from {Path.GetFileName(filePath)}."
        };
        if (skippedDuplicateItems.Count > 0)
        {
            statusParts.Add($"Skipped {FormatCountNoun(skippedDuplicateItems.Count, "duplicate item row", "duplicate item rows")}.");
        }
        if (importResult.SkippedBlankRows > 0)
        {
            statusParts.Add($"Skipped {FormatCountNoun(importResult.SkippedBlankRows, "blank row", "blank rows")}.");
        }

        if (importResult.DefaultedUnitRows > 0)
        {
            statusParts.Add($"Applied default unit to {FormatCountNoun(importResult.DefaultedUnitRows, "row", "rows")}.");
        }

        SetStatusInfo(string.Join(" ", statusParts));
    }

    [RelayCommand]
    private void RemoveRow(PurchaseOrderItemRowViewModel? row)
    {
        var target = row ?? SelectedItem;
        if (target is null)
        {
            return;
        }

        var itemLabel = string.IsNullOrWhiteSpace(target.ItemName) ? "(empty item)" : target.ItemName.Trim();
        var confirmMessage = $"Delete row #{target.LineNo} - {itemLabel}?";
        if (!dialogService.Confirm(confirmMessage, "Delete Row"))
        {
            return;
        }

        var removedIndex = Items.IndexOf(target);
        if (removedIndex < 0)
        {
            return;
        }

        Items.Remove(target);
        RenumberItems();
        TrackRowsRemoved(1, target);

        if (Items.Count == 0)
        {
            SelectedItem = null;
        }
        else
        {
            var nextIndex = Math.Clamp(removedIndex, 0, Items.Count - 1);
            SelectedItem = Items[nextIndex];
        }

        StatusMessage = "Item row removed.";
    }

    [RelayCommand]
    private void ClearItems()
    {
        if (!dialogService.Confirm("Clear all items from the current draft?"))
        {
            return;
        }

        var removedCount = Items.Count;
        Items.Clear();
        SelectedItem = null;
        TrackRowsRemoved(removedCount);
        pendingRowValueChanges.Clear();
        baselineRowValues.Clear();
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
            await CreateDraftAsync(
                setGeneratedFormNo: true,
                cancellationToken: CancellationToken.None);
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
        RefreshAutoBackupStateFromConfiguration();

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

    public async Task UpdateSavedFormStatusAsync(PurchaseOrderListItem row, string? status)
    {
        var normalizedStatus = PurchaseOrderStatuses.Normalize(status);
        if (string.Equals(row.FormStatus, normalizedStatus, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var result = await purchaseOrderService.UpdateFormStatusAsync(row.Id, normalizedStatus, CancellationToken.None);
        if (!result.IsSuccess)
        {
            SetStatusError(result.Message);
            return;
        }

        if (currentOrderId == row.Id)
        {
            FormStatus = normalizedStatus;
        }

        await LoadSavedOrdersAsync();
        SetStatusInfo($"Form {row.FormNo} marked as {normalizedStatus}.");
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

        SetStatusInfo($"Backup created successfully: {Path.GetFileName(actualPath)}");
        if (configuration.Setup.EnableAutoBackup)
        {
            UpdateAutoBackupStatus(actualPath, DateTime.Now);
        }
        else
        {
            UpdateAutoBackupDisabledStatus();
            AutoBackupLatestFileText = $"Latest: {Path.GetFileName(actualPath)}";
        }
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

    private async Task SaveInternalAsync(bool saveAsNew, bool isAutoSave = false)
    {
        if (!isAutoSave)
        {
            RemovePlaceholderRowsBeforeSave();
        }

        if (!TryBuildOrder(out var order, out var validationMessage))
        {
            if (!isAutoSave)
            {
                SetStatusError(validationMessage);
            }

            return;
        }

        if (isAutoSave && (string.IsNullOrWhiteSpace(order.FormNo) || string.IsNullOrWhiteSpace(order.ToName)))
        {
            return;
        }

        var pendingChangesSummary = isAutoSave ? string.Empty : BuildPendingChangesSummary();
        IsBusy = true;

        try
        {
            var result = await purchaseOrderService.SaveAsync(order, saveAsNew, CancellationToken.None);
            if (!result.IsSuccess || result.Value is null)
            {
                if (IsDuplicateFormNoError(result.Message))
                {
                    if (!isAutoSave)
                    {
                        await ResolveDuplicateFormNoAsync(order.FormNo, CancellationToken.None);
                    }

                    return;
                }

                if (!isAutoSave)
                {
                    SetStatusError(result.Message);
                }

                return;
            }

            if (isAutoSave)
            {
                currentOrderId = result.Value.Id;
            }
            else
            {
                suppressAutoSave = true;
                LoadOrder(result.Value);
            }
            await LoadSavedOrdersAsync();
            LastSavedAtText = $"Last save: {DateTime.Now:hh:mm:ss tt}";

            if (isAutoSave)
            {
                SetStatusInfo($"Auto-saved at {DateTime.Now:hh:mm:ss tt}.");
            }
            else
            {
                var message = pendingChangesSummary;
                if (saveAsNew)
                {
                    message = $"Saved as new form. {pendingChangesSummary}";
                }

                SetStatusInfo(message);
            }

            ResetPendingChangeTracking();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed saving purchase order.");

            if (!isAutoSave)
            {
                SetStatusError("Unexpected error while saving purchase order.");
            }
        }
        finally
        {
            suppressAutoSave = false;
            IsBusy = false;
        }
    }

    private bool TryBuildOrder(out PurchaseOrder order, out string validationMessage)
    {
        order = new PurchaseOrder();
        ClearItemValidationErrors();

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

        if (string.IsNullOrWhiteSpace(FormCreator))
        {
            validationMessage = "Form Creator is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(ProductionManager))
        {
            validationMessage = "Production Manager is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(Manager))
        {
            validationMessage = "Manager is required.";
            return false;
        }

        var effectiveRows = Items
            .Where(x => !IsPlaceholderRow(x))
            .ToList();

        var missingItemNameRow = effectiveRows.FirstOrDefault(x => string.IsNullOrWhiteSpace(x.ItemName));
        if (missingItemNameRow is not null)
        {
            missingItemNameRow.HasValidationError = true;
            validationMessage = $"Item name is required for row #{missingItemNameRow.LineNo}.";
            return false;
        }

        var duplicateItemGroups = effectiveRows
            .GroupBy(x => x.ItemName.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .ToList();
        if (duplicateItemGroups.Count > 0)
        {
            foreach (var duplicateGroup in duplicateItemGroups)
            {
                foreach (var duplicateRow in duplicateGroup)
                {
                    duplicateRow.HasValidationError = true;
                }
            }

            var duplicateSummaries = duplicateItemGroups
                .Select(group =>
                {
                    var duplicateRows = string.Join(
                        ", ",
                        group
                            .OrderBy(x => x.LineNo)
                            .Select(x => $"#{x.LineNo}"));
                    return $"'{group.Key}' in {duplicateRows}";
                })
                .ToList();

            validationMessage = $"Item name must be unique. Duplicates found: {string.Join("; ", duplicateSummaries)}.";
            return false;
        }

        var invalidQtyRows = effectiveRows.Where(x => x.Qty < 1).ToList();
        if (invalidQtyRows.Count > 0)
        {
            foreach (var invalidQtyRow in invalidQtyRows)
            {
                invalidQtyRow.HasValidationError = true;
            }

            validationMessage = "Qty must be greater than or equal to 1.";
            return false;
        }

        var invalidUnitRows = effectiveRows.Where(x => string.IsNullOrWhiteSpace(x.Unit)).ToList();
        if (invalidUnitRows.Count > 0)
        {
            foreach (var invalidUnitRow in invalidUnitRows)
            {
                invalidUnitRow.HasValidationError = true;
            }

            validationMessage = "Unit is required for all rows.";
            return false;
        }

        var id = currentOrderId == Guid.Empty ? Guid.NewGuid() : currentOrderId;
        order = new PurchaseOrder
        {
            Id = id,
            FormNo = FormNo,
            FormStatus = PurchaseOrderStatuses.Normalize(FormStatus),
            PoDate = DateOnly.FromDateTime(PoDate.Date),
            ToName = ToName,
            CompanyName = CompanyName,
            Address1 = Address1,
            Address2 = Address2,
            Address3 = Address3,
            PostalCode = PostalCode,
            FormCreator = FormCreator,
            ProductionManager = ProductionManager,
            SecondProductionManager = string.IsNullOrWhiteSpace(SecondProductionManager)
                ? ProductionManager
                : SecondProductionManager,
            Manager = Manager,
            Items = effectiveRows
                .Select((x, index) =>
                {
                    var entity = x.ToEntity(id);
                    entity.LineNo = index + 1;
                    return entity;
                })
                .ToList()
        };

        validationMessage = string.Empty;
        return true;
    }

    private static bool IsPlaceholderRow(PurchaseOrderItemRowViewModel row)
    {
        return string.IsNullOrWhiteSpace(row.ItemName) &&
               string.IsNullOrWhiteSpace(row.ModelNo) &&
               string.IsNullOrWhiteSpace(row.PlanNumber);
    }

    private void ClearItemValidationErrors()
    {
        foreach (var row in Items)
        {
            if (row.HasValidationError)
            {
                row.HasValidationError = false;
            }
        }
    }

    private void EnsureAutoSaveHooks()
    {
        if (autoSaveHooksAttached)
        {
            return;
        }

        autoSaveHooksAttached = true;
        Items.CollectionChanged += Items_CollectionChanged;

        foreach (var row in Items)
        {
            row.PropertyChanged += ItemRow_PropertyChanged;
        }
    }

    private void Items_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (var removed in e.OldItems.OfType<PurchaseOrderItemRowViewModel>())
            {
                removed.PropertyChanged -= ItemRow_PropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (var added in e.NewItems.OfType<PurchaseOrderItemRowViewModel>())
            {
                added.PropertyChanged += ItemRow_PropertyChanged;
            }
        }

        ScheduleAutoSave();
    }

    private void ItemRow_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.PropertyName))
        {
            return;
        }

        if (!AutoSaveTrackedRowProperties.Contains(e.PropertyName))
        {
            return;
        }

        if (sender is PurchaseOrderItemRowViewModel row)
        {
            if (row.HasValidationError)
            {
                row.HasValidationError = false;
            }

            TrackItemFieldChange(row, e.PropertyName);
        }

        ScheduleAutoSave();
    }

    private void ScheduleAutoSave()
    {
        CancelPendingAutoSave();
    }

    private void CancelPendingAutoSave()
    {
        autoSaveDelayCts?.Cancel();
        autoSaveDelayCts?.Dispose();
        autoSaveDelayCts = null;
    }

    private async Task RunAutoSaveAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(AutoSaveDelayMs, cancellationToken);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (cancellationToken.IsCancellationRequested || suppressAutoSave || !initialized)
        {
            return;
        }

        if (autoSaveInProgress)
        {
            autoSaveRequestedWhileSaving = true;
            return;
        }

        if (string.IsNullOrWhiteSpace(FormNo) || string.IsNullOrWhiteSpace(ToName))
        {
            return;
        }

        autoSaveInProgress = true;
        try
        {
            do
            {
                autoSaveRequestedWhileSaving = false;
                await SaveInternalAsync(saveAsNew: false, isAutoSave: true);
            }
            while (autoSaveRequestedWhileSaving && !cancellationToken.IsCancellationRequested);
        }
        finally
        {
            autoSaveInProgress = false;
        }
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

        var previousFormCreator = NormalizeManagerValue(FormCreator);
        var previousProductionManager = NormalizeManagerValue(ProductionManager);
        var previousSecondProductionManager = NormalizeManagerValue(SecondProductionManager);
        var previousManager = NormalizeManagerValue(Manager);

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

        var defaultUnit = ResolveDefaultUnit();
        foreach (var item in Items.Where(x => string.IsNullOrWhiteSpace(x.Unit)))
        {
            item.Unit = defaultUnit;
        }

        Managers.Clear();
        foreach (var m in managers)
        {
            Managers.Add(m);
        }

        FormCreator = ResolveManagerSelection(previousFormCreator, companySettings.DefaultFormCreator, DefaultValues.DefaultManagers[0]);
        ProductionManager = ResolveManagerSelection(previousProductionManager, companySettings.DefaultProductionManager, DefaultValues.DefaultManagers[1]);
        SecondProductionManager = ResolveManagerSelection(previousSecondProductionManager, companySettings.DefaultProductionManager, DefaultValues.DefaultManagers[1]);
        Manager = ResolveManagerSelection(previousManager, companySettings.DefaultManager, DefaultValues.DefaultManagers[2]);

        LogoPath = companySettings.LogoPath ?? environment.DefaultLogoPath;
    }

    private async Task CreateDraftAsync(
        bool setGeneratedFormNo,
        bool preferMostRecentFormNo = false,
        CancellationToken cancellationToken = default)
    {
        var previousSuppressTracking = suppressChangeTracking;
        suppressChangeTracking = true;
        suppressAutoSave = true;

        var previousFormNo = FormNo;
        currentOrderId = Guid.Empty;

        try
        {
            PoDate = DateTime.Today;
            ToName = string.Empty;

            ApplyCompanyDefaults();

            if (!setGeneratedFormNo)
            {
                FormNo = string.Empty;
            }
            else if (preferMostRecentFormNo)
            {
                var recentFormNo = await purchaseOrderService.GetMostRecentFormNoAsync(cancellationToken);
                FormNo = !string.IsNullOrWhiteSpace(recentFormNo)
                    ? recentFormNo.Trim()
                    : await GenerateFormNoAsync(previousFormNo, cancellationToken);
            }
            else
            {
                FormNo = await GenerateFormNoAsync(previousFormNo, cancellationToken);
            }

            Items.Clear();
            AddRowInternal(showStatusMessage: false);
            ResetPendingChangeTracking();
        }
        finally
        {
            suppressAutoSave = false;
            suppressChangeTracking = previousSuppressTracking;
        }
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
        SecondProductionManager = companySettings?.DefaultProductionManager ?? DefaultValues.DefaultManagers[1];
        Manager = companySettings?.DefaultManager ?? DefaultValues.DefaultManagers[2];
        FormStatus = PurchaseOrderStatuses.InProgress;
        LogoPath = companySettings?.LogoPath ?? environment.DefaultLogoPath;
    }

    private async Task<string> GenerateFormNoAsync(string? previousFormNo, CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var yearToken = today.ToString("yy");

        try
        {
            var generated = await purchaseOrderService.GenerateNextFormNoAsync(today, cancellationToken);
            var generatedCounter = ParseAnnualFormNoCounter(generated, yearToken);
            var previousCounter = ParseAnnualFormNoCounter(previousFormNo, yearToken);

            if (generatedCounter.HasValue && previousCounter.HasValue && previousCounter.Value >= generatedCounter.Value)
            {
                return $"A{previousCounter.Value + 1:00}/{yearToken}";
            }

            return generated;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to generate automatic form number.");
            var previousCounter = ParseAnnualFormNoCounter(previousFormNo, yearToken) ?? 0;
            return $"A{previousCounter + 1:00}/{yearToken}";
        }
    }

    private void LoadOrder(PurchaseOrder order)
    {
        var previousSuppressTracking = suppressChangeTracking;
        suppressAutoSave = true;
        suppressChangeTracking = true;
        try
        {
            currentOrderId = order.Id;

            EnsureManagerOptionExists(order.FormCreator);
            EnsureManagerOptionExists(order.ProductionManager);
            EnsureManagerOptionExists(order.SecondProductionManager);
            EnsureManagerOptionExists(order.Manager);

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
            SecondProductionManager = string.IsNullOrWhiteSpace(order.SecondProductionManager)
                ? order.ProductionManager
                : order.SecondProductionManager;
            Manager = order.Manager;
            FormStatus = PurchaseOrderStatuses.Normalize(order.FormStatus);

            Items.Clear();

            foreach (var item in order.Items.OrderBy(x => x.LineNo))
            {
                EnsureUnitOptionExists(item.Unit);
                Items.Add(PurchaseOrderItemRowViewModel.FromEntity(item));
            }

            if (Items.Count == 0)
            {
                AddRowInternal(showStatusMessage: false);
            }

            SelectedItem = Items.FirstOrDefault();
            ResetPendingChangeTracking();
        }
        finally
        {
            suppressChangeTracking = previousSuppressTracking;
            suppressAutoSave = false;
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
        var newRow = new PurchaseOrderItemRowViewModel
        {
            Id = Guid.NewGuid(),
            LineNo = Items.Count + 1,
            Qty = 1,
            Unit = ResolveDefaultUnit()
        };

        Items.Add(newRow);
        SelectedItem = newRow;
        TrackRowsAdded(1, newRow);

        if (showStatusMessage)
        {
            StatusMessage = "Item row added.";
        }
    }

    private string ResolveDefaultUnit()
    {
        var configured = Units.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        return DefaultValues.DefaultUnits[0];
    }

    private ImportItemsResult LoadItemsFromImportFile(string filePath, string defaultUnit)
    {
        var extension = Path.GetExtension(filePath).Trim().ToLowerInvariant();
        var rows = extension switch
        {
            ".xlsx" or ".xls" => ReadRowsFromExcel(filePath),
            ".csv" or ".txt" => ReadRowsFromDelimited(filePath),
            _ => throw new NotSupportedException("Only .xlsx/.xls and .csv/.txt files are supported for import.")
        };

        if (rows.Count > MaxImportRows + 1)
        {
            throw new InvalidDataException($"Import file is too large. Maximum supported rows: {MaxImportRows}.");
        }

        var maxColumns = rows.Select(x => x.Count).DefaultIfEmpty(0).Max();
        if (rows.Count > 0 && maxColumns < 2)
        {
            throw new InvalidDataException("Import file does not contain enough columns. Expected columns like Item, Qty, Unit.");
        }

        return BuildRowsFromImportedCells(rows, defaultUnit);
    }

    private static List<IReadOnlyList<string>> ReadRowsFromExcel(string filePath)
    {
        EnsureExcelEncodingRegistered();

        using var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = ExcelReaderFactory.CreateReader(stream);
        do
        {
            var rows = ReadRowsFromCurrentExcelSheet(reader);
            if (rows.Count == 0)
            {
                continue;
            }

            return rows;
        }
        while (reader.NextResult());

        return [];
    }

    private static List<IReadOnlyList<string>> ReadRowsFromCurrentExcelSheet(IExcelDataReader reader)
    {
        var rows = new List<IReadOnlyList<string>>();
        var started = false;
        var scannedRows = 0;
        var leadingBlankRows = 0;
        var trailingBlankRows = 0;

        while (reader.Read())
        {
            scannedRows++;
            if (scannedRows > MaxScannedExcelRows)
            {
                throw new InvalidDataException(
                    $"Import file is too large or contains excessive empty rows. Maximum supported rows: {MaxImportRows}.");
            }

            var fieldCount = Math.Min(reader.FieldCount, MaxImportColumns);
            if (fieldCount <= 0)
            {
                continue;
            }

            var values = new string[fieldCount];
            var hasData = false;
            for (var i = 0; i < fieldCount; i++)
            {
                values[i] = ConvertExcelCellToString(reader.GetValue(i));
                if (!string.IsNullOrWhiteSpace(values[i]))
                {
                    hasData = true;
                }
            }

            if (!started && !hasData)
            {
                leadingBlankRows++;
                if (leadingBlankRows >= MaxLeadingBlankRowsInExcel)
                {
                    break;
                }

                continue;
            }

            started = true;
            leadingBlankRows = 0;
            rows.Add(values);

            if (rows.Count > MaxImportRows + 1)
            {
                throw new InvalidDataException($"Import file is too large. Maximum supported rows: {MaxImportRows}.");
            }

            if (hasData)
            {
                trailingBlankRows = 0;
            }
            else
            {
                trailingBlankRows++;
                if (trailingBlankRows >= MaxTrailingBlankRowsInExcel)
                {
                    break;
                }
            }
        }

        while (rows.Count > 0 && rows[^1].All(string.IsNullOrWhiteSpace))
        {
            rows.RemoveAt(rows.Count - 1);
        }

        return rows;
    }

    private static void EnsureExcelEncodingRegistered()
    {
        if (excelEncodingRegistered)
        {
            return;
        }

        lock (excelEncodingLock)
        {
            if (excelEncodingRegistered)
            {
                return;
            }

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            excelEncodingRegistered = true;
        }
    }

    private static string ConvertExcelCellToString(object? value)
    {
        return value switch
        {
            null => string.Empty,
            DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            double number => number % 1 == 0
                ? number.ToString("0", CultureInfo.InvariantCulture)
                : number.ToString("0.##########", CultureInfo.InvariantCulture),
            float number => Math.Abs(number % 1) < float.Epsilon
                ? number.ToString("0", CultureInfo.InvariantCulture)
                : number.ToString("0.##########", CultureInfo.InvariantCulture),
            decimal number => number % 1 == 0
                ? number.ToString("0", CultureInfo.InvariantCulture)
                : number.ToString("0.##########", CultureInfo.InvariantCulture),
            bool boolean => boolean ? "TRUE" : "FALSE",
            _ => (Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty).Trim()
        };
    }

    private static List<IReadOnlyList<string>> ReadRowsFromDelimited(string filePath)
    {
        var rows = new List<IReadOnlyList<string>>();
        var firstLine = File.ReadLines(filePath).FirstOrDefault();
        var delimiter = DetectDelimiter(firstLine);

        using var parser = new TextFieldParser(filePath)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        parser.SetDelimiters(delimiter);

        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields();
            if (fields is null)
            {
                continue;
            }

            rows.Add(fields.Select(x => x?.Trim() ?? string.Empty).ToArray());

            if (rows.Count > MaxImportRows + 1)
            {
                throw new InvalidDataException($"Import file is too large. Maximum supported rows: {MaxImportRows}.");
            }
        }

        return rows;
    }

    private static string[] DetectDelimiter(string? firstLine)
    {
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return [","];
        }

        var comma = firstLine.Count(ch => ch == ',');
        var semicolon = firstLine.Count(ch => ch == ';');
        var tab = firstLine.Count(ch => ch == '\t');

        if (tab >= comma && tab >= semicolon && tab > 0)
        {
            return ["\t"];
        }

        if (semicolon > comma && semicolon > 0)
        {
            return [";"];
        }

        return [","];
    }

    private ImportItemsResult BuildRowsFromImportedCells(List<IReadOnlyList<string>> rows, string defaultUnit)
    {
        var result = new ImportItemsResult();
        if (rows.Count == 0)
        {
            return result;
        }

        var (dataStartRow, map) = ResolveImportLayout(rows);
        var duplicateRowsByItem = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

        for (var i = dataStartRow; i < rows.Count; i++)
        {
            var sourceRowNumber = i + 1;
            var row = rows[i];
            if (row.All(string.IsNullOrWhiteSpace))
            {
                result.SkippedBlankRows++;
                continue;
            }

            var itemName = GetCell(row, map.ItemIndex);
            if (string.IsNullOrWhiteSpace(itemName))
            {
                result.Errors.Add($"Row {sourceRowNumber}: Item is required.");
                continue;
            }

            var qtyText = GetCell(row, map.QtyIndex);
            if (!TryParseQuantity(qtyText, out var qty))
            {
                result.Errors.Add($"Row {sourceRowNumber}: Qty '{qtyText}' is invalid (must be >= 1).");
                continue;
            }

            var unit = GetCell(row, map.UnitIndex);
            if (string.IsNullOrWhiteSpace(unit))
            {
                unit = defaultUnit;
                result.DefaultedUnitRows++;
            }

            unit = unit.Trim().ToUpperInvariant();
            itemName = itemName.Trim();

            if (!duplicateRowsByItem.TryGetValue(itemName, out var itemRows))
            {
                itemRows = [];
                duplicateRowsByItem[itemName] = itemRows;
            }

            itemRows.Add(sourceRowNumber);

            result.Rows.Add(new PurchaseOrderItemRowViewModel
            {
                Id = Guid.NewGuid(),
                LineNo = result.Rows.Count + 1,
                ModelNo = NormalizeNullable(GetCell(row, map.ModelIndex)),
                ItemName = itemName,
                Qty = qty,
                Unit = unit,
                PlanNumber = NormalizeNullable(GetCell(row, map.PlanIndex))
            });
        }

        foreach (var duplicate in duplicateRowsByItem.Where(x => x.Value.Count > 1))
        {
            var lineList = string.Join(", ", duplicate.Value.OrderBy(x => x));
            result.Errors.Add($"Duplicate item '{duplicate.Key}' found in rows {lineList}.");
        }

        return result;
    }

    private static (int DataStartRow, ImportColumnMap Map) ResolveImportLayout(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var maxHeaderScan = Math.Min(rows.Count, 6);
        for (var rowIndex = 0; rowIndex < maxHeaderScan; rowIndex++)
        {
            if (TryGetHeaderMap(rows[rowIndex], out var map))
            {
                return (rowIndex + 1, map);
            }
        }

        var defaultMap = new ImportColumnMap(
            ItemIndex: 2,
            ModelIndex: 1,
            QtyIndex: 3,
            UnitIndex: 4,
            PlanIndex: 5);

        return (0, defaultMap);
    }

    private static bool TryGetHeaderMap(IReadOnlyList<string> row, out ImportColumnMap map)
    {
        var itemIndex = -1;
        var modelIndex = -1;
        var qtyIndex = -1;
        var unitIndex = -1;
        var planIndex = -1;

        for (var i = 0; i < row.Count; i++)
        {
            var normalized = NormalizeImportHeader(row[i]);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                continue;
            }

            if (!ImportHeaderAliases.TryGetValue(normalized, out var canonical))
            {
                continue;
            }

            switch (canonical)
            {
                case "item":
                    if (itemIndex < 0)
                    {
                        itemIndex = i;
                    }
                    break;
                case "model":
                    if (modelIndex < 0)
                    {
                        modelIndex = i;
                    }
                    break;
                case "qty":
                    if (qtyIndex < 0)
                    {
                        qtyIndex = i;
                    }
                    break;
                case "unit":
                    if (unitIndex < 0)
                    {
                        unitIndex = i;
                    }
                    break;
                case "plan":
                    if (planIndex < 0)
                    {
                        planIndex = i;
                    }
                    break;
            }
        }

        if (itemIndex < 0)
        {
            map = default;
            return false;
        }

        map = new ImportColumnMap(
            ItemIndex: itemIndex,
            ModelIndex: modelIndex >= 0 ? modelIndex : Math.Max(itemIndex - 1, -1),
            QtyIndex: qtyIndex >= 0 ? qtyIndex : itemIndex + 1,
            UnitIndex: unitIndex >= 0 ? unitIndex : itemIndex + 2,
            PlanIndex: planIndex >= 0 ? planIndex : itemIndex + 3);

        return true;
    }

    private static string NormalizeImportHeader(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            return string.Empty;
        }

        var chars = header
            .Trim()
            .ToLowerInvariant()
            .Where(char.IsLetterOrDigit)
            .ToArray();

        return new string(chars);
    }

    private static string? GetCell(IReadOnlyList<string> row, int index)
    {
        if (index < 0 || index >= row.Count)
        {
            return null;
        }

        return row[index];
    }

    private static bool TryParseQuantity(string? value, out int quantity)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            quantity = 1;
            return true;
        }

        if (int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var integerQty))
        {
            if (integerQty < 1)
            {
                quantity = 0;
                return false;
            }

            quantity = integerQty;
            return true;
        }

        if (double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var decimalQty))
        {
            if (decimalQty < 1)
            {
                quantity = 0;
                return false;
            }

            quantity = Math.Max(1, (int)Math.Round(decimalQty, MidpointRounding.AwayFromZero));
            return true;
        }

        if (double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out decimalQty))
        {
            if (decimalQty < 1)
            {
                quantity = 0;
                return false;
            }

            quantity = Math.Max(1, (int)Math.Round(decimalQty, MidpointRounding.AwayFromZero));
            return true;
        }

        quantity = 0;
        return false;
    }

    private static string? NormalizeNullable(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    private void EnsureUnitOptionExists(string? value)
    {
        var candidate = NormalizeNullable(value);
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return;
        }

        if (Units.Any(x => string.Equals(x, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        Units.Add(candidate);
    }

    private static string BuildImportPreviewSummary(
        string filePath,
        ImportItemsResult importResult,
        bool hasExistingRows)
    {
        var parts = new List<string>
        {
            $"File: {Path.GetFileName(filePath)}",
            $"Rows ready to import: {importResult.Rows.Count}"
        };

        if (importResult.SkippedBlankRows > 0)
        {
            parts.Add($"Skipped blank rows: {importResult.SkippedBlankRows}");
        }

        if (importResult.DefaultedUnitRows > 0)
        {
            parts.Add($"Rows with default unit: {importResult.DefaultedUnitRows}");
        }

        if (hasExistingRows)
        {
            parts.Add("Current item rows exist. You can choose Replace or Append.");
        }
        else
        {
            parts.Add("Imported rows will populate the current empty items list.");
        }

        return string.Join("   |   ", parts);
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

    private static bool IsDuplicateFormNoError(string? message)
    {
        return !string.IsNullOrWhiteSpace(message) &&
               message.Contains("Form No already exists", StringComparison.OrdinalIgnoreCase);
    }

    private async Task ResolveDuplicateFormNoAsync(string duplicateFormNo, CancellationToken cancellationToken)
    {
        var loadExisting = dialogService.ResolveFormNoConflict(duplicateFormNo);
        if (loadExisting)
        {
            var existing = await purchaseOrderService.GetByFormNoAsync(duplicateFormNo, cancellationToken);
            if (existing is null)
            {
                SetStatusError("The existing PO could not be loaded. Please refresh and try again.");
                return;
            }

            LoadOrder(existing);
            SetStatusInfo($"Loaded existing PO {existing.FormNo}.");
            return;
        }

        FormNo = await GenerateFormNoAsync(FormNo, cancellationToken);
        SetStatusInfo($"New unique Form No assigned: {FormNo}. Save again to create/update this PO.");
    }

    private static int? ParseAnnualFormNoCounter(string? formNo, string yearToken)
    {
        if (string.IsNullOrWhiteSpace(formNo))
        {
            return null;
        }

        var normalized = formNo.Trim().ToUpperInvariant();
        var expectedSuffix = "/" + yearToken;
        if (!normalized.EndsWith(expectedSuffix, StringComparison.Ordinal))
        {
            return null;
        }

        var slashIndex = normalized.LastIndexOf('/');
        if (slashIndex <= 1)
        {
            return null;
        }

        var prefix = normalized[..slashIndex];
        if (!prefix.StartsWith('A'))
        {
            return null;
        }

        var numberPart = prefix[1..];
        if (numberPart.Length == 0 || numberPart.Any(ch => !char.IsDigit(ch)))
        {
            return null;
        }

        if (!int.TryParse(numberPart, out var counter) || counter <= 0)
        {
            return null;
        }

        return counter;
    }

    private void SetStatusInfo(string message)
    {
        StatusMessage = message;
    }

    private void SetStatusError(string message)
    {
        StatusMessage = $"Error: {message}";
    }

    private bool IsChangeTrackingSuppressed()
    {
        return suppressChangeTracking || suppressAutoSave || !initialized;
    }

    private void TrackHeaderFieldChange(string propertyName)
    {
        if (IsChangeTrackingSuppressed())
        {
            return;
        }

        var currentValue = GetHeaderComparableValue(propertyName);
        if (!baselineHeaderValues.TryGetValue(propertyName, out var originalValue))
        {
            originalValue = currentValue;
            baselineHeaderValues[propertyName] = originalValue;
        }

        if (string.Equals(originalValue, currentValue, StringComparison.Ordinal))
        {
            pendingHeaderValueChanges.Remove(propertyName);
            return;
        }

        pendingHeaderValueChanges[propertyName] = new ValueChange(originalValue, currentValue);
    }

    private void TrackItemFieldChange(PurchaseOrderItemRowViewModel row, string propertyName)
    {
        if (IsChangeTrackingSuppressed())
        {
            return;
        }

        var rowId = row.Id;
        if (rowId == Guid.Empty)
        {
            rowId = Guid.NewGuid();
            row.Id = rowId;
        }

        if (!baselineRowValues.TryGetValue(rowId, out var baseline))
        {
            baseline = CreateItemRowSnapshot(row);
            baselineRowValues[rowId] = baseline;
        }

        var currentValue = GetItemFieldComparableValue(row, propertyName);
        var originalValue = GetItemFieldComparableValue(baseline, propertyName);

        if (!pendingRowValueChanges.TryGetValue(rowId, out var rowChanges))
        {
            rowChanges = new Dictionary<string, ValueChange>(StringComparer.Ordinal);
            pendingRowValueChanges[rowId] = rowChanges;
        }

        if (string.Equals(originalValue, currentValue, StringComparison.Ordinal))
        {
            rowChanges.Remove(propertyName);
            if (rowChanges.Count == 0)
            {
                pendingRowValueChanges.Remove(rowId);
            }

            return;
        }

        rowChanges[propertyName] = new ValueChange(originalValue, currentValue);
    }

    private void RegisterRowBaseline(PurchaseOrderItemRowViewModel row)
    {
        if (row.Id == Guid.Empty)
        {
            row.Id = Guid.NewGuid();
        }

        baselineRowValues[row.Id] = CreateItemRowSnapshot(row);
    }

    private void TrackRowsAdded(int count = 1, PurchaseOrderItemRowViewModel? addedRow = null)
    {
        if (IsChangeTrackingSuppressed() || count <= 0)
        {
            return;
        }

        pendingRowsAddedCount += count;

        if (addedRow is not null && addedRow.Id != Guid.Empty)
        {
            RegisterRowBaseline(addedRow);
            pendingAddedRowIds.Add(addedRow.Id);
        }
    }

    private void TrackRowsRemoved(int count, PurchaseOrderItemRowViewModel? removedRow = null)
    {
        if (IsChangeTrackingSuppressed() || count <= 0)
        {
            return;
        }

        if (removedRow is not null && removedRow.Id != Guid.Empty)
        {
            if (pendingAddedRowIds.Remove(removedRow.Id))
            {
                pendingRowsAddedCount = Math.Max(0, pendingRowsAddedCount - 1);
            }
            else
            {
                pendingRowsRemovedCount += count;
            }

            pendingRowValueChanges.Remove(removedRow.Id);
            baselineRowValues.Remove(removedRow.Id);
            return;
        }

        pendingRowsRemovedCount += count;
    }

    private void TrackRowsImported(int count, bool replacedExisting)
    {
        if (IsChangeTrackingSuppressed() || count <= 0)
        {
            return;
        }

        pendingRowsImportedCount += count;
        pendingImportReplacedExistingRows |= replacedExisting;
    }

    private void TrackRowsMoved()
    {
        if (IsChangeTrackingSuppressed())
        {
            return;
        }

        pendingRowsMovedCount++;
    }

    private string BuildPendingChangesSummary()
    {
        var parts = new List<string>();
        var addedRowsWithIdentity = Items
            .Where(row => row.Id != Guid.Empty && pendingAddedRowIds.Contains(row.Id))
            .OrderBy(row => row.LineNo)
            .ToList();

        if (pendingHeaderValueChanges.Count > 0)
        {
            var headerChanges = pendingHeaderValueChanges
                .OrderBy(x => HeaderFieldLabels.TryGetValue(x.Key, out var label) ? label : x.Key)
                .Select(x =>
                {
                    var label = HeaderFieldLabels.TryGetValue(x.Key, out var headerLabel)
                        ? headerLabel
                        : x.Key;
                    return $"{label}: {FormatTrackedValue(x.Value.OldValue)} -> {FormatTrackedValue(x.Value.NewValue)}";
                })
                .ToList();

            parts.Add($"Form changed: {string.Join("; ", headerChanges)}.");
        }

        if (addedRowsWithIdentity.Count > 0)
        {
            var addedDetails = addedRowsWithIdentity
                .Select(row =>
                    $"Row {row.LineNo}: Item {FormatTrackedValue(NormalizeComparableText(row.ItemName))}, Qty {row.Qty}, Unit {FormatTrackedValue(NormalizeComparableText(row.Unit))}, Plan {FormatTrackedValue(NormalizeComparableText(row.PlanNumber))}")
                .ToList();

            parts.Add($"New rows: {string.Join("; ", addedDetails)}.");
        }

        if (pendingRowValueChanges.Count > 0)
        {
            var editedRows = Items
                .Where(row =>
                    row.Id != Guid.Empty &&
                    pendingRowValueChanges.ContainsKey(row.Id) &&
                    !pendingAddedRowIds.Contains(row.Id))
                .Select(row =>
                {
                    var fieldChanges = pendingRowValueChanges[row.Id]
                        .OrderBy(x => ItemFieldLabels.TryGetValue(x.Key, out var label) ? label : x.Key)
                        .Select(x =>
                        {
                            var label = ItemFieldLabels.TryGetValue(x.Key, out var itemLabel)
                                ? itemLabel
                                : x.Key;
                            return $"{label}: {FormatTrackedValue(x.Value.OldValue)} -> {FormatTrackedValue(x.Value.NewValue)}";
                        })
                        .ToList();

                    var fieldText = string.Join(", ", fieldChanges);
                    return $"Row {row.LineNo}: {fieldText}";
                })
                .ToList();

            if (editedRows.Count > 0)
            {
                parts.Add($"Rows changed: {string.Join("; ", editedRows)}.");
            }
            else
            {
                var changedRowsCountExcludingNew = Math.Max(0, pendingRowValueChanges.Count - addedRowsWithIdentity.Count);
                parts.Add($"Rows changed: {FormatCountNoun(changedRowsCountExcludingNew, "row", "rows")}.");
            }
        }

        var unresolvedAddedCount = Math.Max(0, pendingRowsAddedCount - addedRowsWithIdentity.Count);
        if (unresolvedAddedCount > 0)
        {
            parts.Add($"Added {FormatCountNoun(unresolvedAddedCount, "row", "rows")}.");
        }

        if (pendingRowsRemovedCount > 0)
        {
            parts.Add($"Removed {FormatCountNoun(pendingRowsRemovedCount, "row", "rows")}.");
        }

        if (pendingRowsMovedCount > 0)
        {
            parts.Add($"Moved {FormatCountNoun(pendingRowsMovedCount, "row", "rows")}.");
        }

        if (pendingRowsImportedCount > 0)
        {
            parts.Add(pendingImportReplacedExistingRows
                ? $"Imported {FormatCountNoun(pendingRowsImportedCount, "row", "rows")}, replaced existing list."
                : $"Imported {FormatCountNoun(pendingRowsImportedCount, "row", "rows")}.");
        }

        return parts.Count == 0
            ? "No changes to save."
            : string.Join(" ", parts);
    }

    private void ResetPendingChangeTracking()
    {
        pendingHeaderValueChanges.Clear();
        pendingRowValueChanges.Clear();
        pendingAddedRowIds.Clear();
        pendingRowsAddedCount = 0;
        pendingRowsRemovedCount = 0;
        pendingRowsMovedCount = 0;
        pendingRowsImportedCount = 0;
        pendingImportReplacedExistingRows = false;
        CaptureBaselineSnapshot();
    }

    private void RemovePlaceholderRowsBeforeSave()
    {
        var placeholderRows = Items
            .Where(IsPlaceholderRow)
            .ToList();

        if (placeholderRows.Count == 0)
        {
            return;
        }

        var previousSuppressTracking = suppressChangeTracking;
        suppressChangeTracking = true;
        try
        {
            foreach (var placeholderRow in placeholderRows)
            {
                Items.Remove(placeholderRow);
            }
        }
        finally
        {
            suppressChangeTracking = previousSuppressTracking;
        }

        foreach (var placeholderRow in placeholderRows)
        {
            TrackRowsRemoved(1, placeholderRow);
        }

        RenumberItems();
        SelectedItem = Items.FirstOrDefault();
    }

    private void CaptureBaselineSnapshot()
    {
        baselineHeaderValues.Clear();
        foreach (var propertyName in HeaderFieldLabels.Keys)
        {
            baselineHeaderValues[propertyName] = GetHeaderComparableValue(propertyName);
        }

        baselineRowValues.Clear();
        foreach (var row in Items)
        {
            if (row.Id == Guid.Empty)
            {
                continue;
            }

            baselineRowValues[row.Id] = CreateItemRowSnapshot(row);
        }
    }

    private string GetHeaderComparableValue(string propertyName)
    {
        return propertyName switch
        {
            nameof(ToName) => NormalizeComparableText(ToName),
            nameof(FormNo) => NormalizeComparableText(FormNo),
            nameof(PoDate) => PoDate.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            nameof(CompanyName) => NormalizeComparableText(CompanyName),
            nameof(Address1) => NormalizeComparableText(Address1),
            nameof(Address2) => NormalizeComparableText(Address2),
            nameof(Address3) => NormalizeComparableText(Address3),
            nameof(PostalCode) => NormalizeComparableText(PostalCode),
            nameof(FormCreator) => NormalizeComparableText(FormCreator),
            nameof(ProductionManager) => NormalizeComparableText(ProductionManager),
            nameof(SecondProductionManager) => NormalizeComparableText(SecondProductionManager),
            nameof(Manager) => NormalizeComparableText(Manager),
            nameof(FormStatus) => NormalizeComparableText(FormStatus),
            _ => string.Empty
        };
    }

    private static ItemRowSnapshot CreateItemRowSnapshot(PurchaseOrderItemRowViewModel row)
    {
        return new ItemRowSnapshot(
            NormalizeComparableText(row.ModelNo),
            NormalizeComparableText(row.ItemName),
            row.Qty,
            NormalizeComparableText(row.Unit),
            NormalizeComparableText(row.PlanNumber));
    }

    private static string GetItemFieldComparableValue(PurchaseOrderItemRowViewModel row, string propertyName)
    {
        return propertyName switch
        {
            nameof(PurchaseOrderItemRowViewModel.ModelNo) => NormalizeComparableText(row.ModelNo),
            nameof(PurchaseOrderItemRowViewModel.ItemName) => NormalizeComparableText(row.ItemName),
            nameof(PurchaseOrderItemRowViewModel.Qty) => row.Qty.ToString(CultureInfo.InvariantCulture),
            nameof(PurchaseOrderItemRowViewModel.Unit) => NormalizeComparableText(row.Unit),
            nameof(PurchaseOrderItemRowViewModel.PlanNumber) => NormalizeComparableText(row.PlanNumber),
            _ => string.Empty
        };
    }

    private static string GetItemFieldComparableValue(ItemRowSnapshot row, string propertyName)
    {
        return propertyName switch
        {
            nameof(PurchaseOrderItemRowViewModel.ModelNo) => row.ModelNo,
            nameof(PurchaseOrderItemRowViewModel.ItemName) => row.ItemName,
            nameof(PurchaseOrderItemRowViewModel.Qty) => row.Qty.ToString(CultureInfo.InvariantCulture),
            nameof(PurchaseOrderItemRowViewModel.Unit) => row.Unit,
            nameof(PurchaseOrderItemRowViewModel.PlanNumber) => row.PlanNumber,
            _ => string.Empty
        };
    }

    private static string NormalizeComparableText(string? value)
    {
        return value?.Trim() ?? string.Empty;
    }

    private static string FormatTrackedValue(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "(empty)" : value;
    }

    private static string FormatCountNoun(int count, string singular, string? plural = null)
    {
        var resolvedPlural = string.IsNullOrWhiteSpace(plural) ? singular + "s" : plural;
        return count == 1 ? $"1 {singular}" : $"{count} {resolvedPlural}";
    }

    private void StartFooterClock()
    {
        CurrentTimeText = DateTime.Now.ToString("hh:mm:ss tt");
        if (footerClockTimer is not null)
        {
            return;
        }

        footerClockTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        footerClockTimer.Tick += (_, _) => CurrentTimeText = DateTime.Now.ToString("hh:mm:ss tt");
        footerClockTimer.Start();
    }

    private void InitializeAutoBackupStatus()
    {
        var latestBackup = GetLatestBackupFile();
        AutoBackupFolderText = $"Folder: {ToCompactPath(environment.BackupDirectory)}";
        if (latestBackup is null)
        {
            AutoBackupStatusText = "Auto backup 24h | Last: --";
            AutoBackupLatestFileText = "Latest: --";
            return;
        }

        UpdateAutoBackupStatus(latestBackup.FullName, latestBackup.LastWriteTime);
    }

    private void StartAutoBackupScheduler()
    {
        if (autoBackupTimer is not null)
        {
            return;
        }

        autoBackupTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = AutoBackupCheckInterval
        };

        autoBackupTimer.Tick += (_, _) => _ = RunAutoBackupIfDueAsync();
        autoBackupTimer.Start();
    }

    private void RefreshAutoBackupStateFromConfiguration()
    {
        if (configuration.Setup.EnableAutoBackup)
        {
            InitializeAutoBackupStatus();
            _ = RunAutoBackupIfDueAsync();
            return;
        }

        UpdateAutoBackupDisabledStatus();
    }

    private void UpdateAutoBackupDisabledStatus()
    {
        var latestBackup = GetLatestBackupFile();
        AutoBackupStatusText = "Auto backup OFF";
        AutoBackupFolderText = $"Folder: {ToCompactPath(environment.BackupDirectory)}";
        AutoBackupLatestFileText = latestBackup is null
            ? "Latest: --"
            : $"Latest: {latestBackup.Name}";
    }

    private async Task RunAutoBackupIfDueAsync()
    {
        if (!await autoBackupGate.WaitAsync(0))
        {
            return;
        }

        try
        {
            if (!configuration.Setup.EnableAutoBackup)
            {
                UpdateAutoBackupDisabledStatus();
                return;
            }

            var latestBackup = GetLatestBackupFile();
            if (latestBackup is not null)
            {
                UpdateAutoBackupStatus(latestBackup.FullName, latestBackup.LastWriteTime);
                var elapsed = DateTime.Now - latestBackup.LastWriteTime;
                if (elapsed < AutoBackupInterval)
                {
                    return;
                }
            }

            var result = await backupRestoreService.BackupAsync(environment.BackupDirectory, CancellationToken.None);
            if (!result.IsSuccess || string.IsNullOrWhiteSpace(result.Value))
            {
                logger.LogWarning("Auto backup failed. {Message}", result.Message);
                AutoBackupStatusText = $"Auto backup failed at {DateTime.Now:yyyy-MM-dd hh:mm tt}";
                AutoBackupFolderText = $"Folder: {ToCompactPath(environment.BackupDirectory)}";
                SetStatusError($"Auto backup failed. {result.Message}");
                return;
            }

            UpdateAutoBackupStatus(result.Value, DateTime.Now);
            SetStatusInfo("Auto backup created successfully.");
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Unexpected error while running auto backup.");
            AutoBackupStatusText = $"Auto backup failed at {DateTime.Now:yyyy-MM-dd hh:mm tt}";
            AutoBackupFolderText = $"Folder: {ToCompactPath(environment.BackupDirectory)}";
            SetStatusError("Auto backup failed due to an unexpected error.");
        }
        finally
        {
            autoBackupGate.Release();
        }
    }

    private FileInfo? GetLatestBackupFile()
    {
        try
        {
            var directory = environment.BackupDirectory;
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return null;
            }

            return new DirectoryInfo(directory)
                .GetFiles("*.backup")
                .OrderByDescending(x => x.LastWriteTimeUtc)
                .FirstOrDefault();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to read backup directory '{BackupDirectory}'.", environment.BackupDirectory);
            return null;
        }
    }

    private void UpdateAutoBackupStatus(string latestBackupPath, DateTime backupAt)
    {
        var backupDirectory = Path.GetDirectoryName(latestBackupPath);
        AutoBackupStatusText = $"Auto backup 24h | Last: {backupAt:yyyy-MM-dd hh:mm tt}";
        AutoBackupFolderText = $"Folder: {ToCompactPath(backupDirectory ?? environment.BackupDirectory)}";
        AutoBackupLatestFileText = $"Latest: {Path.GetFileName(latestBackupPath)}";
    }

    private static string ToCompactPath(string? fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return "--";
        }

        var normalized = fullPath.Trim();
        var parts = normalized
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length <= 4)
        {
            return normalized;
        }

        return $"{parts[0]}{Path.DirectorySeparatorChar}{parts[1]}{Path.DirectorySeparatorChar}...{Path.DirectorySeparatorChar}{parts[^2]}{Path.DirectorySeparatorChar}{parts[^1]}";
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

    public void MoveRow(PurchaseOrderItemRowViewModel sourceItem, int insertIndex)
    {
        var sourceIndex = Items.IndexOf(sourceItem);
        if (sourceIndex < 0)
        {
            return;
        }

        var boundedInsertIndex = Math.Max(0, Math.Min(insertIndex, Items.Count));
        if (boundedInsertIndex > sourceIndex)
        {
            boundedInsertIndex--;
        }

        if (boundedInsertIndex == sourceIndex)
        {
            return;
        }

        Items.RemoveAt(sourceIndex);
        Items.Insert(boundedInsertIndex, sourceItem);

        RenumberItems();
        SelectedItem = sourceItem;
        TrackRowsMoved();
        StatusMessage = $"Item row moved to #{sourceItem.LineNo}.";
    }

    private void EnsureManagerOptionExists(string? value)
    {
        var candidate = NormalizeManagerValue(value);
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return;
        }

        if (Managers.Any(x => string.Equals(x, candidate, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        Managers.Add(candidate);
    }

    private string ResolveManagerSelection(string? preferredValue, string? defaultValue, string fallbackValue)
    {
        var preferredCandidate = NormalizeManagerValue(preferredValue);
        if (!string.IsNullOrWhiteSpace(preferredCandidate))
        {
            EnsureManagerOptionExists(preferredCandidate);
            return Managers.FirstOrDefault(x => string.Equals(x, preferredCandidate, StringComparison.OrdinalIgnoreCase))
                ?? preferredCandidate;
        }

        var defaultCandidate = NormalizeManagerValue(defaultValue);
        if (!string.IsNullOrWhiteSpace(defaultCandidate))
        {
            EnsureManagerOptionExists(defaultCandidate);
            return Managers.FirstOrDefault(x => string.Equals(x, defaultCandidate, StringComparison.OrdinalIgnoreCase))
                ?? defaultCandidate;
        }

        var fallbackCandidate = NormalizeManagerValue(fallbackValue);
        if (!string.IsNullOrWhiteSpace(fallbackCandidate))
        {
            EnsureManagerOptionExists(fallbackCandidate);
            return Managers.FirstOrDefault(x => string.Equals(x, fallbackCandidate, StringComparison.OrdinalIgnoreCase))
                ?? fallbackCandidate;
        }

        return Managers.FirstOrDefault() ?? string.Empty;
    }

    private static string NormalizeManagerValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim();
    }
}
