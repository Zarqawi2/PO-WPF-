using Microsoft.Extensions.DependencyInjection;
using POManager.Core.Abstractions;
using POManager.Setup.Services;

namespace POManager.Setup;

public static class DependencyInjection
{
    public static IServiceCollection AddSetupLayer(this IServiceCollection services)
    {
        services.AddSingleton<IPostgresProvisioningService, PostgresProvisioningService>();
        services.AddSingleton<IPostgresInstallerService, PostgresInstallerService>();
        services.AddSingleton<IBackupRestoreService, BackupRestoreService>();

        return services;
    }
}
