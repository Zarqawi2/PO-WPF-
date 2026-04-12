using POManager.Core.Entities;
using POManager.Wpf.ViewModels;

namespace POManager.Wpf.Services;

public interface IDialogService
{
    bool Confirm(string message, string title = "PO Manager");

    void ShowInfo(string message, string title = "PO Manager");

    void ShowError(string message, string title = "PO Manager");

    string? PickImageFile();

    string? PickBackupFile();

    string? PickBackupSavePath(string suggestedFileName, string? initialDirectory);

    string? PickPdfSavePath(string suggestedFileName, string? initialDirectory);

    string? PickItemsImportFile();

    IReadOnlyList<PurchaseOrderItemRowViewModel>? ShowImportPreviewDialog(IReadOnlyList<PurchaseOrderItemRowViewModel> rows, string summaryText);

    ImportMergeChoice ChooseImportMergeChoice(int existingRowsCount, int importingRowsCount);

    bool ShowCompanySettingsDialog();

    bool ShowReportAdjustDialog();

    bool ShowSavedOrdersDialog();

    bool ShowReportPreviewDialog(PurchaseOrder order, CompanySettings companySettings);

    bool PromptForAdminPin();

    bool ResolveFormNoConflict(string formNo);
}
