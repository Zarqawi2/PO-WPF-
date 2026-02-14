using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using POManager.Core.Configuration;
using POManager.Core.Entities;
using POManager.Wpf.Models;
using POManager.Wpf.Views;

namespace POManager.Wpf.Services;

public sealed class DialogService(
    IServiceProvider serviceProvider,
    AppRuntimeConfiguration configuration,
    BootstrappedEnvironment environment) : IDialogService
{
    public bool Confirm(string message, string title = "PO Manager")
    {
        return ShowActionDialog(title, message, "Yes", "Cancel", ActionDialogTone.Warning);
    }

    public void ShowInfo(string message, string title = "PO Manager")
    {
        ShowActionDialog(title, message, "OK", null, ActionDialogTone.Info);
    }

    public void ShowError(string message, string title = "PO Manager")
    {
        ShowActionDialog(title, message, "OK", null, ActionDialogTone.Danger);
    }

    public string? PickImageFile()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Image files (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? PickBackupFile()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "PostgreSQL backup (*.backup)|*.backup|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? PickBackupSavePath(string suggestedFileName, string? initialDirectory)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "PostgreSQL backup (*.backup)|*.backup|All files (*.*)|*.*",
            DefaultExt = ".backup",
            AddExtension = true,
            FileName = suggestedFileName,
            OverwritePrompt = true
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? PickPdfSavePath(string suggestedFileName, string? initialDirectory)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "PDF file (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            FileName = suggestedFileName,
            OverwritePrompt = true
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public bool ShowCompanySettingsDialog()
    {
        var window = serviceProvider.GetRequiredService<CompanySettingsWindow>();
        if (Application.Current?.MainWindow is Window owner && owner != window)
        {
            window.Owner = owner;
        }

        return window.ShowDialog() == true;
    }

    public bool ShowReportAdjustDialog()
    {
        var window = serviceProvider.GetRequiredService<ReportAdjustWindow>();
        if (Application.Current?.MainWindow is Window owner && owner != window)
        {
            window.Owner = owner;
        }

        return window.ShowDialog() == true;
    }

    public bool ShowSavedOrdersDialog()
    {
        var window = serviceProvider.GetRequiredService<SavedOrdersWindow>();
        if (Application.Current?.MainWindow is Window owner && owner != window)
        {
            window.Owner = owner;
        }

        return window.ShowDialog() == true;
    }

    public bool ShowReportPreviewDialog(PurchaseOrder order, CompanySettings companySettings)
    {
        var snapshot = ReportPreviewSnapshot.From(order, companySettings, configuration, environment);
        var window = new ReportPreviewWindow(snapshot);

        if (Application.Current?.MainWindow is Window owner && owner != window)
        {
            window.Owner = owner;
        }

        return window.ShowDialog() == true;
    }

    public bool PromptForAdminPin()
    {
        var window = serviceProvider.GetRequiredService<PinPromptWindow>();
        if (Application.Current?.MainWindow is Window owner && owner != window)
        {
            window.Owner = owner;
        }

        return window.ShowDialog() == true;
    }

    private bool ShowActionDialog(
        string title,
        string message,
        string primaryText,
        string? secondaryText,
        ActionDialogTone tone)
    {
        var window = new ActionDialogWindow(title, message, primaryText, secondaryText, tone);
        if (Application.Current?.MainWindow is Window owner && owner != window)
        {
            window.Owner = owner;
        }

        return window.ShowDialog() == true;
    }
}
