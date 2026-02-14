using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using POManager.Data.Persistence;

namespace POManager.Data;

public sealed class POManagerDesignTimeDbContextFactory : IDesignTimeDbContextFactory<POManagerDbContext>
{
    public POManagerDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("POMANAGER_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=pomanager;Username=pomanager_user;Password=pomanager_password;Include Error Detail=true";

        var optionsBuilder = new DbContextOptionsBuilder<POManagerDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new POManagerDbContext(optionsBuilder.Options);
    }
}
