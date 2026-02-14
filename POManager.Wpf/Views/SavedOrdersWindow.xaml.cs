using System.Windows;
using System.Windows.Controls;
using POManager.Core.Models;
using POManager.Wpf.ViewModels;

namespace POManager.Wpf.Views;

public partial class SavedOrdersWindow : Window
{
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
}
