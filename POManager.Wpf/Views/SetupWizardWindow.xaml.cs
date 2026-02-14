using System.Windows;
using POManager.Wpf.ViewModels;

namespace POManager.Wpf.Views;

public partial class SetupWizardWindow : Window
{
    private readonly SetupWizardViewModel viewModel;

    public SetupWizardWindow(SetupWizardViewModel viewModel)
    {
        InitializeComponent();
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowState = WindowState.Normal;
        ResizeMode = ResizeMode.CanResize;

        DataContext = viewModel;
        this.viewModel = viewModel;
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
