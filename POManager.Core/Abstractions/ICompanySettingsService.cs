using POManager.Core.Entities;
using POManager.Core.Models;

namespace POManager.Core.Abstractions;

public interface ICompanySettingsService
{
    Task<CompanySettings> GetAsync(CancellationToken cancellationToken = default);

    Task<OperationResult<CompanySettings>> SaveAsync(
        CompanySettings settings,
        string? newAdminPin,
        CancellationToken cancellationToken = default);

    Task<bool> ValidateAdminPinAsync(string pin, CancellationToken cancellationToken = default);
}
