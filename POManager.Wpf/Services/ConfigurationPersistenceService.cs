using POManager.Core.Configuration;
using POManager.Wpf.Models;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace POManager.Wpf.Services;

public sealed class ConfigurationPersistenceService(BootstrappedEnvironment environment) : IConfigurationPersistenceService
{
    public async Task SaveAsync(AppRuntimeConfiguration configuration, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            POManager = configuration
        };

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });

        await File.WriteAllTextAsync(environment.ProductionSettingsPath, json, cancellationToken);
    }
}
