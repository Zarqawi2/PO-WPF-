using Microsoft.Extensions.Configuration;
using POManager.Core.Configuration;
using POManager.Wpf.Models;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace POManager.Wpf.Services;

public static class ConfigurationBootstrapper
{
    public static (BootstrappedEnvironment Environment, AppRuntimeConfiguration Configuration, IConfigurationRoot RawConfiguration) Initialize()
    {
        var appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "POManager");

        var configDirectory = Path.Combine(appDataDirectory, "config");
        var logsDirectory = Path.Combine(appDataDirectory, "logs");
        var exportsDirectory = Path.Combine(appDataDirectory, "exports");
        var backupDirectory = Path.Combine(appDataDirectory, "backup");

        Directory.CreateDirectory(appDataDirectory);
        Directory.CreateDirectory(configDirectory);
        Directory.CreateDirectory(logsDirectory);
        Directory.CreateDirectory(exportsDirectory);
        Directory.CreateDirectory(backupDirectory);

        var defaultLogoPath = ResolveBundledDefaultLogoPath();

        var appSettingsPath = Path.Combine(configDirectory, "appsettings.json");
        var productionSettingsPath = Path.Combine(configDirectory, "appsettings.Production.json");

        if (!File.Exists(appSettingsPath))
        {
            WriteDefaultAppSettings(appSettingsPath, exportsDirectory);
        }

        if (!File.Exists(productionSettingsPath))
        {
            File.WriteAllText(productionSettingsPath, "{\n  \"POManager\": {}\n}\n");
        }

        var configurationRoot = new ConfigurationBuilder()
            .AddJsonFile(appSettingsPath, optional: false, reloadOnChange: true)
            .AddJsonFile(productionSettingsPath, optional: true, reloadOnChange: true)
            .Build();

        var runtimeConfiguration = configurationRoot
            .GetSection(AppRuntimeConfiguration.SectionName)
            .Get<AppRuntimeConfiguration>() ?? new AppRuntimeConfiguration();

        if (string.IsNullOrWhiteSpace(runtimeConfiguration.Reporting.DefaultExportDirectory))
        {
            runtimeConfiguration.Reporting.DefaultExportDirectory = exportsDirectory;
        }

        if (string.IsNullOrWhiteSpace(runtimeConfiguration.Setup.BundledInstallerPath))
        {
            runtimeConfiguration.Setup.BundledInstallerPath = Path.Combine(
                AppContext.BaseDirectory,
                "Dependencies",
                "PostgreSQL",
                "postgresql-installer.exe");
        }

        runtimeConfiguration.Appearance.Theme = string.IsNullOrWhiteSpace(runtimeConfiguration.Appearance.Theme)
            ? ThemeKeys.ArcticBlue
            : runtimeConfiguration.Appearance.Theme;

        runtimeConfiguration.Appearance.FontFamily = string.IsNullOrWhiteSpace(runtimeConfiguration.Appearance.FontFamily)
            ? AppearanceDefaults.DefaultFontFamily
            : runtimeConfiguration.Appearance.FontFamily.Trim();

        runtimeConfiguration.Appearance.FontSize = double.IsNaN(runtimeConfiguration.Appearance.FontSize) ||
                                                   double.IsInfinity(runtimeConfiguration.Appearance.FontSize)
            ? AppearanceDefaults.DefaultFontSize
            : Math.Max(
                AppearanceDefaults.MinFontSize,
                Math.Min(AppearanceDefaults.MaxFontSize, runtimeConfiguration.Appearance.FontSize));

        var environment = new BootstrappedEnvironment
        {
            AppDataDirectory = appDataDirectory,
            ConfigDirectory = configDirectory,
            AppSettingsPath = appSettingsPath,
            ProductionSettingsPath = productionSettingsPath,
            LogsDirectory = logsDirectory,
            ExportsDirectory = exportsDirectory,
            BackupDirectory = backupDirectory,
            DefaultLogoPath = defaultLogoPath
        };

        return (environment, runtimeConfiguration, configurationRoot);
    }

    private static void WriteDefaultAppSettings(string appSettingsPath, string exportsDirectory)
    {
        var generatedPassword = CreateRandomPassword();

        var payload = new
        {
            POManager = new
            {
                Database = new
                {
                    Host = "localhost",
                    Port = 5432,
                    Database = "pomanager",
                    Username = "pomanager_user",
                    Password = generatedPassword,
                    AdminDatabase = "postgres",
                    AdminUsername = "postgres",
                    AdminPassword = "postgres",
                    UseRemoteServer = false,
                    OverrideConnectionString = (string?)null
                },
                Setup = new
                {
                    SeedSampleData = false,
                    BundledInstallerPath = (string?)null,
                    PostgresBinPath = (string?)null,
                    EnableAdminPin = false,
                    EnableAutoBackup = true
                },
                Appearance = new
                {
                    Theme = ThemeKeys.ArcticBlue,
                    FontFamily = AppearanceDefaults.DefaultFontFamily,
                    FontSize = AppearanceDefaults.DefaultFontSize
                },
                Reporting = new
                {
                    DefaultExportDirectory = exportsDirectory,
                    ThemePresetKey = "classic",
                    PreviewScalePercent = 100,
                    LogoScalePercent = 100,
                    TitleFontSize = 25,
                    ToBoxWidth = 420,
                    ItemsRowHeight = 34,
                    SignatureRowHeight = 40,
                    PdfPageMargin = 20,
                    PaperBackgroundColor = ReportingColorDefaults.PaperBackground,
                    TitleTextColor = ReportingColorDefaults.TitleText,
                    BodyTextColor = ReportingColorDefaults.BodyText,
                    TableHeaderBackgroundColor = ReportingColorDefaults.TableHeaderBackground,
                    TableHeaderTextColor = ReportingColorDefaults.TableHeaderText,
                    TableRowPrimaryColor = ReportingColorDefaults.TableRowPrimary,
                    TableRowAlternateColor = ReportingColorDefaults.TableRowAlternate,
                    TableBorderColor = ReportingColorDefaults.TableBorder,
                    SignatureBackgroundColor = ReportingColorDefaults.SignatureBackground
                }
            }
        };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });

        File.WriteAllText(appSettingsPath, json);
    }

    private static string CreateRandomPassword()
    {
        Span<byte> buffer = stackalloc byte[18];
        RandomNumberGenerator.Fill(buffer);
        return Convert.ToBase64String(buffer)
            .Replace("/", "A", StringComparison.Ordinal)
            .Replace("+", "Z", StringComparison.Ordinal)
            .Replace("=", string.Empty, StringComparison.Ordinal);
    }

    private static string ResolveBundledDefaultLogoPath()
    {
        var assetDirectory = Path.Combine(AppContext.BaseDirectory, "Assets");
        var candidates = new[] { "default-logo.png", "default-logo.jpg", "default-logo.jpeg" };

        foreach (var fileName in candidates)
        {
            var candidate = Path.Combine(assetDirectory, fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return Path.Combine(assetDirectory, candidates[0]);
    }
}
