using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using POManager.Core.Abstractions;
using POManager.Core.Constants;
using POManager.Core.Entities;
using POManager.Data.Persistence;

namespace POManager.Data.Services;

public sealed class DatabaseMigrationService(
    IDbContextFactory<POManagerDbContext> dbContextFactory,
    ILogger<DatabaseMigrationService> logger) : IDatabaseMigrationService
{
    public async Task ApplyMigrationsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.MigrateAsync(cancellationToken);
    }

    public async Task SeedDefaultsAsync(bool includeSampleData, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        if (!await db.CompaniesSettings.AnyAsync(cancellationToken))
        {
            db.CompaniesSettings.Add(new CompanySettings());
        }

        if (includeSampleData && !await db.PurchaseOrders.AnyAsync(cancellationToken))
        {
            var sampleOrder = new PurchaseOrder
            {
                FormNo = "A48/025",
                PoDate = DateOnly.FromDateTime(DateTime.Today),
                ToName = DefaultValues.DefaultToName,
                CompanyName = DefaultValues.CompanyName,
                Address1 = DefaultValues.Address1,
                Address2 = DefaultValues.Address2,
                Address3 = DefaultValues.Address3,
                PostalCode = DefaultValues.PostalCode,
                FormCreator = DefaultValues.DefaultManagers[0],
                ProductionManager = DefaultValues.DefaultManagers[1],
                SecondProductionManager = DefaultValues.DefaultManagers[1],
                Manager = DefaultValues.DefaultManagers[2],
                FormStatus = PurchaseOrderStatuses.InProgress,
                Items =
                [
                    new PurchaseOrderItem
                    {
                        LineNo = 1,
                        ModelNo = "0505-09-04967135",
                        ItemName = "Brake for motor SEW BE 11A/80Nm",
                        Qty = 2,
                        Unit = "PCS",
                        PlanNumber = string.Empty
                    }
                ]
            };

            db.PurchaseOrders.Add(sampleOrder);
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Database defaults seeded.");
    }

    public async Task<string?> GetCurrentMigrationAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var applied = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
        return applied.LastOrDefault();
    }
}
