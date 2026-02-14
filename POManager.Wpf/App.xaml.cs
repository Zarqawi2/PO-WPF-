using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using POManager.Core.Abstractions;
using POManager.Core.Configuration;
using POManager.Core;
using POManager.Data;
using POManager.Reporting;
using POManager.Setup;
using POManager.Wpf.Models;
using POManager.Wpf.Services;
using POManager.Wpf.ViewModels;
using POManager.Wpf.Views;
using Serilog;
using System.IO;
using System.Windows;

namespace POManager.Wpf;

public partial class App : Application
{
    private IHost? host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        try
        {
            var bootstrap = ConfigurationBootstrapper.Initialize();
            host = BuildHost(bootstrap.Environment, bootstrap.Configuration);

            await host.StartAsync();

            var themeService = host.Services.GetRequiredService<IThemeService>();
            themeService.ApplyTheme(bootstrap.Configuration.Appearance.Theme);

            var provisioningService = host.Services.GetRequiredService<IPostgresProvisioningService>();
            var provisioningResult = await provisioningService.EnsureProvisionedAsync();

            if (provisioningResult.State != POManager.Core.Models.ProvisioningState.Ready)
            {
                var setupWindow = host.Services.GetRequiredService<SetupWizardWindow>();
                var setupResult = setupWindow.ShowDialog();

                if (setupResult != true)
                {
                    Shutdown();
                    return;
                }

                provisioningResult = await provisioningService.EnsureProvisionedAsync();
            }

            if (provisioningResult.State != POManager.Core.Models.ProvisioningState.Ready)
            {
                MessageBox.Show(
                    $"Database is still not reachable.\n{provisioningResult.Message}",
                    "PO Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                Shutdown();
                return;
            }

            var migrationService = host.Services.GetRequiredService<IDatabaseMigrationService>();
            await migrationService.ApplyMigrationsAsync();
            await migrationService.SeedDefaultsAsync(bootstrap.Configuration.Setup.SeedSampleData);

            var window = host.Services.GetRequiredService<MainWindow>();
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow = window;
            window.Show();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Startup failed: {exception.Message}",
                "PO Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(-1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (host is not null)
        {
            await host.StopAsync();
            host.Dispose();
        }

        Log.CloseAndFlush();

        base.OnExit(e);
    }

    private static IHost BuildHost(BootstrappedEnvironment environment, AppRuntimeConfiguration configuration)
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(environment.LogsDirectory, "pomanager-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 20)
            .CreateLogger();

        return Host.CreateDefaultBuilder()
            .UseSerilog()
            .ConfigureServices(services =>
            {
                services.AddSingleton(environment);
                services.AddSingleton(configuration);

                services.AddCoreServices();
                services.AddDataLayer();
                services.AddSetupLayer();
                services.AddReportingLayer();

                services.AddSingleton<IDialogService, DialogService>();
                services.AddSingleton<IConfigurationPersistenceService, ConfigurationPersistenceService>();
                services.AddSingleton<IThemeService, ThemeService>();

                services.AddSingleton<MainWindowViewModel>();
                services.AddSingleton<MainWindow>();

                services.AddTransient<SetupWizardViewModel>();
                services.AddTransient<SetupWizardWindow>();

                services.AddTransient<CompanySettingsViewModel>();
                services.AddTransient<CompanySettingsWindow>();

                services.AddTransient<ReportAdjustViewModel>();
                services.AddTransient<ReportAdjustWindow>();

                services.AddTransient<SavedOrdersWindow>();

                services.AddTransient<PinPromptWindow>();
            })
            .Build();
    }
}
