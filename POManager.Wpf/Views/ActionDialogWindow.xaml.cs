using System.Windows;
using System.Windows.Media;

namespace POManager.Wpf.Views;

public enum ActionDialogTone
{
    Info,
    Success,
    Warning,
    Danger
}

public partial class ActionDialogWindow : Window
{
    public ActionDialogWindow(
        string title,
        string message,
        string primaryButtonText,
        string? secondaryButtonText,
        ActionDialogTone tone)
    {
        InitializeComponent();

        Title = title;
        DialogTitleText.Text = title;
        DialogMessageText.Text = message;
        PrimaryButton.Content = string.IsNullOrWhiteSpace(primaryButtonText) ? "OK" : primaryButtonText;
        PrimaryButton.IsDefault = true;

        if (string.IsNullOrWhiteSpace(secondaryButtonText))
        {
            SecondaryButton.Visibility = Visibility.Collapsed;
            PrimaryButton.IsCancel = true;
        }
        else
        {
            SecondaryButton.Content = secondaryButtonText;
            SecondaryButton.Visibility = Visibility.Visible;
            SecondaryButton.IsCancel = true;
        }

        ApplyTone(tone);
    }

    private void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void SecondaryButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void ApplyTone(ActionDialogTone tone)
    {
        var (primaryKey, primaryFallback, badgeBackgroundKey, badgeBackgroundFallback, badgeBorderKey, badgeBorderFallback, badgeTextKey, badgeTextFallback) = tone switch
        {
            ActionDialogTone.Success => ("SuccessGreenBrush", "#1F8E5A", "SuccessSoftBackgroundBrush", "#EAF8F1", "SuccessSoftBorderBrush", "#97D1B6", "SuccessSoftTextBrush", "#146B43"),
            ActionDialogTone.Warning => ("WarningAmberBrush", "#C7861E", "WarningSoftBackgroundBrush", "#FFF7EA", "WarningSoftBorderBrush", "#E2BE86", "WarningSoftTextBrush", "#8A5808"),
            ActionDialogTone.Danger => ("DangerRedBrush", "#BC3C3C", "DangerSoftBackgroundBrush", "#FFF0F0", "DangerSoftBorderBrush", "#E0AAAA", "DangerSoftTextBrush", "#9C1B1B"),
            _ => ("InfoBlueBrush", "#2F6FD6", "InfoSoftBackgroundBrush", "#EAF3FF", "InfoSoftBorderBrush", "#8EB4E8", "InfoSoftTextBrush", "#124E8A")
        };

        ToneBar.Background = ResolveBrush(primaryKey, primaryFallback);
        Badge.Background = ResolveBrush(badgeBackgroundKey, badgeBackgroundFallback);
        Badge.BorderBrush = ResolveBrush(badgeBorderKey, badgeBorderFallback);
        BadgeText.Foreground = ResolveBrush(badgeTextKey, badgeTextFallback);
        BadgeText.Text = tone switch
        {
            ActionDialogTone.Success => "SUCCESS",
            ActionDialogTone.Warning => "WARNING",
            ActionDialogTone.Danger => "ALERT",
            _ => "INFO"
        };

        PrimaryButton.Background = ResolveBrush(primaryKey, primaryFallback);
        PrimaryButton.BorderBrush = ResolveBrush(primaryKey, primaryFallback);
    }

    private static Brush ParseBrush(string hex)
    {
        return (Brush)new BrushConverter().ConvertFromString(hex)!;
    }

    private static Brush ResolveBrush(string key, string fallbackHex)
    {
        if (Application.Current?.Resources[key] is Brush resourceBrush)
        {
            return resourceBrush;
        }

        return ParseBrush(fallbackHex);
    }
}
