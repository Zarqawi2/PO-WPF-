using POManager.Core.Models;

namespace POManager.Core.Abstractions;

public interface IPostgresInstallerService
{
    Task<OperationResult> InstallLocalPostgresAsync(CancellationToken cancellationToken = default);
}
