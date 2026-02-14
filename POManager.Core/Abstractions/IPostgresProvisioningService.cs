using POManager.Core.Models;

namespace POManager.Core.Abstractions;

public interface IPostgresProvisioningService
{
    Task<DatabaseProvisioningResult> EnsureProvisionedAsync(CancellationToken cancellationToken = default);
}
