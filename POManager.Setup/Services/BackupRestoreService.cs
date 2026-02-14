using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;
using POManager.Core.Abstractions;
using POManager.Core.Configuration;
using POManager.Core.Models;

namespace POManager.Setup.Services;

public sealed class BackupRestoreService(
    AppRuntimeConfiguration configuration,
    ILogger<BackupRestoreService> logger) : IBackupRestoreService
{
    public async Task<OperationResult<string>> BackupAsync(string outputDirectory, CancellationToken cancellationToken = default)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);

            var filePath = Path.Combine(
                outputDirectory,
                $"pomanager_{DateTime.Now:yyyyMMdd_HHmmss}.backup");

            var connection = new NpgsqlConnectionStringBuilder(configuration.Database.BuildAppConnectionString());

            var arguments =
                $"--format=custom --no-owner --no-privileges --file \"{filePath}\" --host \"{connection.Host}\" --port {connection.Port} --username \"{connection.Username}\" --dbname \"{connection.Database}\"";

            var result = await RunProcessAsync(
                ResolveBinary("pg_dump"),
                arguments,
                connection.Password ?? string.Empty,
                cancellationToken);

            if (!result.IsSuccess)
            {
                return OperationResult<string>.Failure(result.Message);
            }

            return OperationResult<string>.Success(filePath, "Backup completed.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Backup failed.");
            return OperationResult<string>.Failure($"Backup failed: {exception.Message}");
        }
    }

    public async Task<OperationResult> RestoreAsync(string backupFilePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(backupFilePath))
        {
            return OperationResult.Failure("Backup file was not found.");
        }

        try
        {
            var connection = new NpgsqlConnectionStringBuilder(configuration.Database.BuildAppConnectionString());

            var arguments =
                $"--clean --if-exists --no-owner --no-privileges --host \"{connection.Host}\" --port {connection.Port} --username \"{connection.Username}\" --dbname \"{connection.Database}\" \"{backupFilePath}\"";

            var result = await RunProcessAsync(
                ResolveBinary("pg_restore"),
                arguments,
                connection.Password ?? string.Empty,
                cancellationToken);

            return result;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Restore failed.");
            return OperationResult.Failure($"Restore failed: {exception.Message}");
        }
    }

    private string ResolveBinary(string toolName)
    {
        var executable = $"{toolName}.exe";

        var configuredBinPath = NormalizeDirectoryPath(configuration.Setup.PostgresBinPath);
        if (!string.IsNullOrWhiteSpace(configuredBinPath))
        {
            var fullPath = Path.Combine(configuredBinPath, executable);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        var bundledBin = Path.Combine(AppContext.BaseDirectory, "Dependencies", "PostgreSQL", "bin", executable);
        if (File.Exists(bundledBin))
        {
            return bundledBin;
        }

        if (TryResolveFromPath(executable, out var fromPath))
        {
            return fromPath;
        }

        var installed = ResolveFromProgramFiles(executable);
        return installed ?? toolName;
    }

    private static bool TryResolveFromPath(string executable, out string resolvedPath)
    {
        resolvedPath = string.Empty;
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        foreach (var segment in path.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                var candidate = Path.Combine(segment, executable);
                if (File.Exists(candidate))
                {
                    resolvedPath = candidate;
                    return true;
                }
            }
            catch
            {
                // Skip malformed PATH entries.
            }
        }

        return false;
    }

    private static string? ResolveFromProgramFiles(string executable)
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };

        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root))
            {
                continue;
            }

            var postgresRoot = Path.Combine(root, "PostgreSQL");
            if (!Directory.Exists(postgresRoot))
            {
                continue;
            }

            var candidates = Directory.GetDirectories(postgresRoot)
                .OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase);

            foreach (var versionDir in candidates)
            {
                var candidate = Path.Combine(versionDir, "bin", executable);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static string? NormalizeDirectoryPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return raw.Trim().Trim('"');
    }

    private static async Task<OperationResult> RunProcessAsync(
        string fileName,
        string arguments,
        string password,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true
        };

        startInfo.Environment["PGPASSWORD"] = password;

        Process? process;
        try
        {
            process = Process.Start(startInfo);
        }
        catch (Exception exception)
        {
            return OperationResult.Failure(
                $"Unable to start '{fileName}'. Ensure PostgreSQL client tools are installed (pg_dump/pg_restore). Details: {exception.Message}");
        }

        if (process is null)
        {
            return OperationResult.Failure($"Unable to start process '{fileName}'.");
        }

        await process.WaitForExitAsync(cancellationToken);
        var error = await process.StandardError.ReadToEndAsync(cancellationToken);

        if (process.ExitCode == 0)
        {
            return OperationResult.Success();
        }

        var message = string.IsNullOrWhiteSpace(error)
            ? $"Process '{fileName}' failed with exit code {process.ExitCode}."
            : error.Trim();

        return OperationResult.Failure(message);
    }
}
