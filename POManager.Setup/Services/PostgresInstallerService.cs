using System.Diagnostics;
using Microsoft.Extensions.Logging;
using POManager.Core.Abstractions;
using POManager.Core.Configuration;
using POManager.Core.Models;

namespace POManager.Setup.Services;

public sealed class PostgresInstallerService(
    AppRuntimeConfiguration configuration,
    ILogger<PostgresInstallerService> logger) : IPostgresInstallerService
{
    public async Task<OperationResult> InstallLocalPostgresAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var scriptPath = Path.Combine(Path.GetTempPath(), "pomanager-install-postgres.ps1");
            await File.WriteAllTextAsync(scriptPath, BuildScript(), cancellationToken);
            var powershellPath = ResolvePowerShellPath();

            var bundledInstallerPath = configuration.Setup.BundledInstallerPath;
            var bundledArgument = string.IsNullOrWhiteSpace(bundledInstallerPath)
                ? string.Empty
                : $" -BundledInstallerPath '{bundledInstallerPath.Replace("'", "''")}'";
            var adminPassword = string.IsNullOrWhiteSpace(configuration.Database.AdminPassword)
                ? "postgres"
                : configuration.Database.AdminPassword;
            var adminPasswordArgument = $" -AdminPassword '{adminPassword.Replace("'", "''")}'";

            var startInfo = new ProcessStartInfo
            {
                FileName = powershellPath,
                Arguments = $"-NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{scriptPath}\"{bundledArgument}{adminPasswordArgument}",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };

            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return OperationResult.Failure("Unable to start PostgreSQL setup process.");
            }

            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode == 0)
            {
                return OperationResult.Success("PostgreSQL setup completed.");
            }

            logger.LogWarning("PostgreSQL installer exited with code {ExitCode}.", process.ExitCode);
            return OperationResult.Failure("PostgreSQL setup failed. Check installer permissions and logs.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed launching PostgreSQL setup.");
            return OperationResult.Failure($"PostgreSQL setup failed: {exception.Message}");
        }
    }

    private static string ResolvePowerShellPath()
    {
        var systemDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System);
        if (!string.IsNullOrWhiteSpace(systemDirectory))
        {
            var fullPath = Path.Combine(systemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        return "powershell.exe";
    }

    private static string BuildScript()
    {
               return """
               param(
                   [string]$BundledInstallerPath = '',
                   [string]$AdminPassword = 'postgres'
               )

               $ErrorActionPreference = 'Stop'

               function Start-PostgresServiceIfAvailable {
                   $service = Get-Service | Where-Object { $_.Name -like 'postgresql*' } | Select-Object -First 1
                   if ($null -ne $service) {
                       if ($service.Status -ne 'Running') { Start-Service -Name $service.Name }
                       return $true
                   }
                   return $false
               }

               if (Start-PostgresServiceIfAvailable) { exit 0 }

               if ($BundledInstallerPath -and (Test-Path $BundledInstallerPath)) {
                   Write-Host 'Running bundled PostgreSQL installer...'
                   $args = \"--mode unattended --unattendedmodeui none --superpassword `\"$AdminPassword`\" --servicepassword `\"$AdminPassword`\"\"
                   $process = Start-Process -FilePath $BundledInstallerPath -ArgumentList $args -Wait -PassThru
                   if ($process.ExitCode -ne 0) { exit $process.ExitCode }
               }
               elseif (Get-Command winget -ErrorAction SilentlyContinue) {
                   Write-Host 'Installing PostgreSQL through winget...'
                   winget install --id PostgreSQL.PostgreSQL.16 -e --silent --accept-package-agreements --accept-source-agreements
               }
               else {
                   Write-Error 'No bundled installer and winget is not available.'
               }

               Start-Sleep -Seconds 2
               if (Start-PostgresServiceIfAvailable) { exit 0 }
               Write-Error 'PostgreSQL service was not found after setup.'
               """;
    }
}
