namespace POManager.Core.Abstractions;

public interface IDatabaseMigrationService
{
    Task ApplyMigrationsAsync(CancellationToken cancellationToken = default);

    Task SeedDefaultsAsync(bool includeSampleData, CancellationToken cancellationToken = default);

    Task<string?> GetCurrentMigrationAsync(CancellationToken cancellationToken = default);
}
