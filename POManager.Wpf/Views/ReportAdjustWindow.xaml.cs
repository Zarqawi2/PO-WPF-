using System.Windows;
using POManager.Wpf.ViewModels;

namespace POManager.Wpf.Views;

public partial class ReportAdjustWindow : Window
{
    private readonly ReportAdjustViewModel viewModel;

    public ReportAdjustWindow(ReportAdjustViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        DataContext = viewModel;
        viewModel.RequestClose += OnRequestClose;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        await viewModel.InitializeAsync();
    }

    private void OnRequestClose(bool result)
    {
        DialogResult = result;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        viewModel.RequestClose -= OnRequestClose;
        base.OnClosed(e);
    }
}
