using POManager.Core.Configuration;
using POManager.Core.Models;

namespace POManager.Core.Abstractions;

public interface IBackupRestoreService
{
    Task<OperationResult<string>> BackupAsync(string outputDirectory, CancellationToken cancellationToken = default);

    Task<OperationResult> RestoreAsync(string backupFilePath, CancellationToken cancellationToken = default);
}
