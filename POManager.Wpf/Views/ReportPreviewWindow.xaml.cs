using System.Windows;
using POManager.Wpf.Models;

namespace POManager.Wpf.Views;

public partial class ReportPreviewWindow : Window
{
    public ReportPreviewWindow(ReportPreviewSnapshot snapshot)
    {
        InitializeComponent();
        DataContext = snapshot;
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
