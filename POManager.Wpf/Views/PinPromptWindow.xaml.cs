using System.Windows;
using POManager.Core.Abstractions;

namespace POManager.Wpf.Views;

public partial class PinPromptWindow : Window
{
    private readonly ICompanySettingsService companySettingsService;

    public PinPromptWindow(ICompanySettingsService companySettingsService)
    {
        InitializeComponent();
        this.companySettingsService = companySettingsService;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private async void Unlock_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = string.Empty;

        var pin = PinBox.Password;
        var valid = await companySettingsService.ValidateAdminPinAsync(pin, CancellationToken.None);

        if (!valid)
        {
            ErrorText.Text = "Invalid Admin PIN.";
            return;
        }

        DialogResult = true;
        Close();
    }
}
