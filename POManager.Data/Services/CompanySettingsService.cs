using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using POManager.Core.Abstractions;
using POManager.Core.Entities;
using POManager.Core.Models;
using POManager.Core.Utilities;
using POManager.Data.Persistence;

namespace POManager.Data.Services;

public sealed class CompanySettingsService(
    IDbContextFactory<POManagerDbContext> dbContextFactory,
    ILogger<CompanySettingsService> logger) : ICompanySettingsService
{
    public async Task<CompanySettings> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var settings = await db.CompaniesSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is not null)
        {
            return settings;
        }

        var defaultSettings = new CompanySettings();

        db.CompaniesSettings.Add(defaultSettings);
        await db.SaveChangesAsync(cancellationToken);

        return defaultSettings;
    }

    public async Task<OperationResult<CompanySettings>> SaveAsync(
        CompanySettings settings,
        string? newAdminPin,
        CancellationToken cancellationToken = default)
    {
        try
        {
            settings.UnitsCsv = CsvParser.Normalize(settings.UnitsCsv, settings.GetUnits());
            settings.ManagersCsv = CsvParser.Normalize(settings.ManagersCsv, settings.GetManagers());
            settings.UpdatedAtUtc = DateTime.UtcNow;

            if (newAdminPin is not null)
            {
                settings.AdminPinHash = string.IsNullOrWhiteSpace(newAdminPin)
                    ? null
                    : PinHashing.HashPin(newAdminPin.Trim());
            }

            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

            var existing = await db.CompaniesSettings.FirstOrDefaultAsync(cancellationToken);
            if (existing is null)
            {
                if (settings.Id == Guid.Empty)
                {
                    settings.Id = Guid.NewGuid();
                }

                db.CompaniesSettings.Add(settings);
            }
            else
            {
                existing.CompanyName = settings.CompanyName.Trim();
                existing.Address1 = settings.Address1.Trim();
                existing.Address2 = settings.Address2.Trim();
                existing.Address3 = settings.Address3.Trim();
                existing.PostalCode = settings.PostalCode.Trim();
                existing.LogoPath = string.IsNullOrWhiteSpace(settings.LogoPath) ? null : settings.LogoPath.Trim();
                existing.UnitsCsv = settings.UnitsCsv;
                existing.ManagersCsv = settings.ManagersCsv;
                existing.DefaultFormCreator = settings.DefaultFormCreator.Trim();
                existing.DefaultProductionManager = settings.DefaultProductionManager.Trim();
                existing.DefaultManager = settings.DefaultManager.Trim();
                existing.UpdatedAtUtc = settings.UpdatedAtUtc;

                if (newAdminPin is not null)
                {
                    existing.AdminPinHash = settings.AdminPinHash;
                }

                settings = existing;
            }

            await db.SaveChangesAsync(cancellationToken);
            return OperationResult<CompanySettings>.Success(settings, "Setting saved.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save setting.");
            return OperationResult<CompanySettings>.Failure("Unable to save setting.");
        }
    }

    public async Task<bool> ValidateAdminPinAsync(string pin, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var hash = await db.CompaniesSettings
            .AsNoTracking()
            .Select(x => x.AdminPinHash)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(hash))
        {
            return true;
        }

        return PinHashing.Verify(pin, hash);
    }
}
