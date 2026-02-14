using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using POManager.Core.Abstractions;
using POManager.Data.Persistence;
using POManager.Data.Services;

namespace POManager.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddDataLayer(this IServiceCollection services)
    {
        services.AddSingleton<IDbContextFactory<POManagerDbContext>, RuntimeDbContextFactory>();

        services.AddSingleton<IPurchaseOrderService, PurchaseOrderService>();
        services.AddSingleton<ICompanySettingsService, CompanySettingsService>();
        services.AddSingleton<IDatabaseMigrationService, DatabaseMigrationService>();

        return services;
    }
}
