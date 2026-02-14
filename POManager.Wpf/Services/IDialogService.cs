using POManager.Core.Entities;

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

    bool ShowCompanySettingsDialog();

    bool ShowReportAdjustDialog();

    bool ShowSavedOrdersDialog();

    bool ShowReportPreviewDialog(PurchaseOrder order, CompanySettings companySettings);

    bool PromptForAdminPin();
}
