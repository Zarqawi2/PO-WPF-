using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POManager.Core.Abstractions;
using POManager.Core.Configuration;
using POManager.Wpf.Services;

namespace POManager.Wpf.ViewModels;

public partial class SetupWizardViewModel(
    IPostgresProvisioningService provisioningService,
    IPostgresInstallerService installerService,
    AppRuntimeConfiguration configuration,
    IConfigurationPersistenceService configurationPersistenceService) : ObservableObject
{
    [ObservableProperty]
    private string statusMessage = "Checking PostgreSQL availability...";

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string detailMessage = string.Empty;

    [ObservableProperty]
    private string host = string.Empty;

    [ObservableProperty]
    private int port = 5432;

    [ObservableProperty]
    private string database = string.Empty;

    [ObservableProperty]
    private string username = string.Empty;

    [ObservableProperty]
    private string password = string.Empty;

    [ObservableProperty]
    private string adminDatabase = string.Empty;

    [ObservableProperty]
    private string adminUsername = string.Empty;

    [ObservableProperty]
    private string adminPassword = string.Empty;

    [ObservableProperty]
    private bool useRemoteServer;

    public string ServerDisplay => $"{Host}:{Port}";

    public string DatabaseDisplay => $"{Database} (User: {Username})";

    public string ConnectionModeDisplay => UseRemoteServer ? "Remote PostgreSQL server" : "Local PostgreSQL server";

    public bool CanInteract => !IsBusy;

    public event Action<bool>? RequestClose;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        LoadFromConfiguration();
        await CheckProvisioningAsync(closeIfReady: true, cancellationToken);
    }

    [RelayCommand]
    private async Task RunOneClickSetupAsync()
    {
        if (!await SaveConfigurationAsync())
        {
            return;
        }

        IsBusy = true;
        DetailMessage = string.Empty;

        try
        {
            StatusMessage = "Running one-click PostgreSQL setup...";
            var installResult = await installerService.InstallLocalPostgresAsync(CancellationToken.None);
            if (!installResult.IsSuccess)
            {
                StatusMessage = "Setup failed.";
                DetailMessage = installResult.Message;
                return;
            }

            await CheckProvisioningAsync(closeIfReady: true, CancellationToken.None);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RetryAsync()
    {
        if (!await SaveConfigurationAsync())
        {
            return;
        }

        DetailMessage = string.Empty;
        await CheckProvisioningAsync(closeIfReady: true, CancellationToken.None);
    }

    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }

    private async Task CheckProvisioningAsync(bool closeIfReady, CancellationToken cancellationToken)
    {
        IsBusy = true;

        try
        {
            StatusMessage = $"Checking connection to {ServerDisplay}, database '{Database}'...";
            var result = await provisioningService.EnsureProvisionedAsync(cancellationToken);

            StatusMessage = result.Message;
            DetailMessage = result.Exception?.Message ?? string.Empty;

            if (closeIfReady && result.State == POManager.Core.Models.ProvisioningState.Ready)
            {
                RequestClose?.Invoke(true);
            }
        }
        catch (Exception exception)
        {
            StatusMessage = "Unexpected error while checking PostgreSQL connection.";
            DetailMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnHostChanged(string value) => NotifyConnectionDisplayChanged();

    partial void OnPortChanged(int value) => NotifyConnectionDisplayChanged();

    partial void OnDatabaseChanged(string value) => NotifyConnectionDisplayChanged();

    partial void OnUsernameChanged(string value) => NotifyConnectionDisplayChanged();

    partial void OnUseRemoteServerChanged(bool value) => NotifyConnectionDisplayChanged();

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanInteract));
    }

    private void NotifyConnectionDisplayChanged()
    {
        OnPropertyChanged(nameof(ServerDisplay));
        OnPropertyChanged(nameof(DatabaseDisplay));
        OnPropertyChanged(nameof(ConnectionModeDisplay));
    }

    private void LoadFromConfiguration()
    {
        Host = configuration.Database.Host;
        Port = configuration.Database.Port;
        Database = configuration.Database.Database;
        Username = configuration.Database.Username;
        Password = configuration.Database.Password;
        AdminDatabase = configuration.Database.AdminDatabase;
        AdminUsername = configuration.Database.AdminUsername;
        AdminPassword = configuration.Database.AdminPassword;
        UseRemoteServer = configuration.Database.UseRemoteServer;
    }

    private async Task<bool> SaveConfigurationAsync()
    {
        var host = Host.Trim();
        var database = Database.Trim();
        var username = Username.Trim();
        var password = Password.Trim();
        var adminDatabase = AdminDatabase.Trim();
        var adminUsername = AdminUsername.Trim();
        var adminPassword = AdminPassword.Trim();

        if (string.IsNullOrWhiteSpace(host))
        {
            StatusMessage = "PostgreSQL host is required.";
            return false;
        }

        if (Port <= 0 || Port > 65535)
        {
            StatusMessage = "PostgreSQL port must be between 1 and 65535.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(database) || string.IsNullOrWhiteSpace(username))
        {
            StatusMessage = "Database name and username are required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            StatusMessage = "Database password is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(adminDatabase) || string.IsNullOrWhiteSpace(adminUsername))
        {
            StatusMessage = "Admin database and admin username are required.";
            return false;
        }

        configuration.Database.Host = host;
        configuration.Database.Port = Port;
        configuration.Database.Database = database;
        configuration.Database.Username = username;
        configuration.Database.Password = password;
        configuration.Database.AdminDatabase = adminDatabase;
        configuration.Database.AdminUsername = adminUsername;
        configuration.Database.AdminPassword = adminPassword;
        configuration.Database.UseRemoteServer = UseRemoteServer;

        try
        {
            await configurationPersistenceService.SaveAsync(configuration, CancellationToken.None);
            return true;
        }
        catch (Exception exception)
        {
            StatusMessage = $"Failed to save configuration: {exception.Message}";
            return false;
        }
    }
}
