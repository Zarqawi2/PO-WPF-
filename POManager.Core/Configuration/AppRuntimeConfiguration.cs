namespace POManager.Core.Configuration;

public sealed class AppRuntimeConfiguration
{
    public const string SectionName = "POManager";

    public DatabaseOptions Database { get; set; } = new();

    public SetupOptions Setup { get; set; } = new();

    public AppearanceOptions Appearance { get; set; } = new();

    public ReportingOptions Reporting { get; set; } = new();
}

public sealed class DatabaseOptions
{
    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 5432;

    public string Database { get; set; } = "pomanager";

    public string Username { get; set; } = "pomanager_user";

    public string Password { get; set; } = "pomanager_password";

    public string AdminDatabase { get; set; } = "postgres";

    public string AdminUsername { get; set; } = "postgres";

    public string AdminPassword { get; set; } = "postgres";

    public bool UseRemoteServer { get; set; }

    public string? OverrideConnectionString { get; set; }

    public string BuildAppConnectionString()
    {
        if (!string.IsNullOrWhiteSpace(OverrideConnectionString))
        {
            return OverrideConnectionString;
        }

        return BuildConnectionString(Database, Username, Password, pooling: true);
    }

    public string BuildAdminConnectionString()
    {
        return BuildConnectionString(AdminDatabase, AdminUsername, AdminPassword, pooling: false);
    }

    private string BuildConnectionString(string database, string username, string password, bool pooling)
    {
        return string.Join(';',
        [
            $"Host={Host}",
            $"Port={Port}",
            $"Database={database}",
            $"Username={username}",
            $"Password={password}",
            $"Pooling={pooling}",
            "Include Error Detail=true",
            "Timeout=8",
            "Command Timeout=60"
        ]);
    }
}

public sealed class SetupOptions
{
    public bool SeedSampleData { get; set; } = false;

    public string? BundledInstallerPath { get; set; }

    public string? PostgresBinPath { get; set; }

    public bool EnableAdminPin { get; set; }

    public bool EnableAutoBackup { get; set; } = true;
}

public sealed class AppearanceOptions
{
    public string Theme { get; set; } = ThemeKeys.ArcticBlue;

    public string FontFamily { get; set; } = AppearanceDefaults.DefaultFontFamily;

    public double FontSize { get; set; } = AppearanceDefaults.DefaultFontSize;
}

public static class AppearanceDefaults
{
    public const string DefaultFontFamily = "Bahnschrift";

    public const double DefaultFontSize = 12d;

    public const double MinFontSize = 10d;

    public const double MaxFontSize = 18d;
}

public sealed class ReportingOptions
{
    public string DefaultExportDirectory { get; set; } = string.Empty;

    public string ThemePresetKey { get; set; } = "classic";

    public double PreviewScalePercent { get; set; } = 100;

    public double LogoScalePercent { get; set; } = 100;

    public double TitleFontSize { get; set; } = 25;

    public double ToBoxWidth { get; set; } = 420;

    public double ItemsRowHeight { get; set; } = 34;

    public double SignatureRowHeight { get; set; } = 40;

    public double PdfPageMargin { get; set; } = 20;

    public string PaperBackgroundColor { get; set; } = ReportingColorDefaults.PaperBackground;

    public string TitleTextColor { get; set; } = ReportingColorDefaults.TitleText;

    public string BodyTextColor { get; set; } = ReportingColorDefaults.BodyText;

    public string TableHeaderBackgroundColor { get; set; } = ReportingColorDefaults.TableHeaderBackground;

    public string TableHeaderTextColor { get; set; } = ReportingColorDefaults.TableHeaderText;

    public string TableRowPrimaryColor { get; set; } = ReportingColorDefaults.TableRowPrimary;

    public string TableRowAlternateColor { get; set; } = ReportingColorDefaults.TableRowAlternate;

    public string TableBorderColor { get; set; } = ReportingColorDefaults.TableBorder;

    public string SignatureBackgroundColor { get; set; } = ReportingColorDefaults.SignatureBackground;
}

public static class ThemeKeys
{
    public const string ArcticBlue = "arctic_blue";
    public const string EmeraldMint = "emerald_mint";
    public const string WarmSand = "warm_sand";
    public const string MidnightSlate = "midnight_slate";
    public const string RoseQuartz = "rose_quartz";
}
