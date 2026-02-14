namespace POManager.Wpf.Models;

public sealed class BootstrappedEnvironment
{
    public required string AppDataDirectory { get; init; }

    public required string ConfigDirectory { get; init; }

    public required string AppSettingsPath { get; init; }

    public required string ProductionSettingsPath { get; init; }

    public required string LogsDirectory { get; init; }

    public required string ExportsDirectory { get; init; }

    public required string BackupDirectory { get; init; }

    public required string DefaultLogoPath { get; init; }
}
