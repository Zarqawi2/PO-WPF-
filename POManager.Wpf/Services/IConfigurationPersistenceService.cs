using POManager.Core.Configuration;

namespace POManager.Wpf.Services;

public interface IConfigurationPersistenceService
{
    Task SaveAsync(AppRuntimeConfiguration configuration, CancellationToken cancellationToken = default);
}
