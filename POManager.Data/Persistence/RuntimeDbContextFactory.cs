using Microsoft.EntityFrameworkCore;
using POManager.Core.Configuration;

namespace POManager.Data.Persistence;

public sealed class RuntimeDbContextFactory(AppRuntimeConfiguration configuration) : IDbContextFactory<POManagerDbContext>
{
    public POManagerDbContext CreateDbContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<POManagerDbContext>();
        optionsBuilder.UseNpgsql(
            configuration.Database.BuildAppConnectionString(),
            builder => builder.MigrationsAssembly(typeof(POManagerDbContext).Assembly.FullName));

        return new POManagerDbContext(optionsBuilder.Options);
    }

    public Task<POManagerDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(CreateDbContext());
    }
}
