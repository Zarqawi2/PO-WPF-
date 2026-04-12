using System.Windows;
using System.ComponentModel;
using System.Windows.Input;
using POManager.Wpf.ViewModels;

namespace POManager.Wpf.Views;

public partial class CompanySettingsWindow : Window
{
    private readonly CompanySettingsViewModel viewModel;

    public CompanySettingsWindow(CompanySettingsViewModel viewModel)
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

    protected override void OnClosing(CancelEventArgs e)
    {
        if (DialogResult != true)
        {
            viewModel.RevertUnsavedTheme();
        }

        base.OnClosing(e);
    }

    private void AutoBackupPathTextBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (viewModel.CopyAutoBackupPathCommand.CanExecute(null))
        {
            viewModel.CopyAutoBackupPathCommand.Execute(null);
            e.Handled = true;
        }
    }
}
