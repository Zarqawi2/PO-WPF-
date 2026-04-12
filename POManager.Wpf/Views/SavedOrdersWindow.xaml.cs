using System.Windows;
using System.Windows.Controls;
using POManager.Core.Models;
using POManager.Wpf.ViewModels;

namespace POManager.Wpf.Views;

public partial class SavedOrdersWindow : Window
{
    private bool statusUpdateInProgress;

    public SavedOrdersWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private async void OpenAndClose_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: PurchaseOrderListItem row })
        {
            return;
        }

        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        await viewModel.OpenCommand.ExecuteAsync(row);
        Close();
    }

    private async void StatusComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (statusUpdateInProgress ||
            sender is not ComboBox comboBox ||
            comboBox.DataContext is not PurchaseOrderListItem row ||
            DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (!comboBox.IsDropDownOpen && !comboBox.IsKeyboardFocusWithin)
        {
            return;
        }

        var selectedStatus = comboBox.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(selectedStatus) ||
            string.Equals(row.FormStatus, selectedStatus, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        statusUpdateInProgress = true;
        try
        {
            await viewModel.UpdateSavedFormStatusAsync(row, selectedStatus);
        }
        finally
        {
            statusUpdateInProgress = false;
        }
    }
}
