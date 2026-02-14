using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Npgsql;
using POManager.Core.Abstractions;
using POManager.Core.Configuration;
using POManager.Core.Models;

namespace POManager.Setup.Services;

public sealed class PostgresProvisioningService(
    AppRuntimeConfiguration configuration,
    ILogger<PostgresProvisioningService> logger) : IPostgresProvisioningService
{
    public async Task<DatabaseProvisioningResult> EnsureProvisionedAsync(CancellationToken cancellationToken = default)
    {
        var appConnectionString = configuration.Database.BuildAppConnectionString();
        var appConnection = await TryConnectAsync(appConnectionString, cancellationToken);
        var privilegesNeedRepair = false;

        if (appConnection.IsSuccess)
        {
            var privilegeProbe = await ProbeAppPrivilegesAsync(cancellationToken);
            if (privilegeProbe.IsReady)
            {
                return DatabaseProvisioningResult.Ready("Application database connection is available.");
            }

            privilegesNeedRepair = true;
        }

        var databaseMissing = appConnection.Exception?.SqlState == "3D000";
        var adminConnectionString = configuration.Database.BuildAdminConnectionString();

        try
        {
            await using var adminConnection = new NpgsqlConnection(adminConnectionString);
            await adminConnection.OpenAsync(cancellationToken);

            await EnsureRoleAsync(adminConnection, cancellationToken);
            await EnsureDatabaseAsync(adminConnection, cancellationToken);
            await GrantDatabasePrivilegesAsync(adminConnection, cancellationToken);
            await EnsureSchemaPrivilegesAsync(cancellationToken);

            var appConnectionAfterProvision = await TryConnectAsync(appConnectionString, cancellationToken);
            if (appConnectionAfterProvision.IsSuccess)
            {
                var afterPrivilegeProbe = await ProbeAppPrivilegesAsync(cancellationToken);
                if (!afterPrivilegeProbe.IsReady)
                {
                    return DatabaseProvisioningResult.NeedsSetup(afterPrivilegeProbe.Message);
                }

                if (privilegesNeedRepair)
                {
                    return DatabaseProvisioningResult.Ready("Database connection and permissions repaired successfully.");
                }

                return databaseMissing
                    ? DatabaseProvisioningResult.Ready($"Database '{configuration.Database.Database}' created and connection is available.")
                    : DatabaseProvisioningResult.Ready("Database provisioned successfully.");
            }

            if (appConnectionAfterProvision.Exception is not null)
            {
                return DatabaseProvisioningResult.NeedsSetup(BuildAppFailureMessage(appConnectionAfterProvision.Exception));
            }

            return DatabaseProvisioningResult.NeedsSetup("PostgreSQL is reachable, but app credentials are still invalid. Run One-click Setup.");
        }
        catch (NpgsqlException npgsqlException)
        {
            logger.LogWarning(npgsqlException, "PostgreSQL provisioning needs setup.");

            if (databaseMissing)
            {
                return DatabaseProvisioningResult.NeedsSetup(
                    $"Database '{configuration.Database.Database}' does not exist and could not be created. {BuildAdminFailureMessage(npgsqlException)}");
            }

            return DatabaseProvisioningResult.NeedsSetup(BuildAdminFailureMessage(npgsqlException));
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unexpected error while provisioning PostgreSQL.");
            return DatabaseProvisioningResult.Failed("Unexpected provisioning error.", exception);
        }
    }

    private async Task<(bool IsSuccess, NpgsqlException? Exception)> TryConnectAsync(
        string connectionString,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            return (true, null);
        }
        catch (NpgsqlException exception)
        {
            return (false, exception);
        }
        catch
        {
            return (false, null);
        }
    }

    private async Task EnsureRoleAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        var roleName = EnsureSafeIdentifier(configuration.Database.Username, nameof(configuration.Database.Username));

        await using var roleExistsCommand = new NpgsqlCommand(
            "SELECT 1 FROM pg_roles WHERE rolname = @role_name;",
            connection);

        roleExistsCommand.Parameters.AddWithValue("role_name", configuration.Database.Username);

        var roleExists = await roleExistsCommand.ExecuteScalarAsync(cancellationToken) is not null;
        var passwordLiteral = EscapeSqlLiteral(configuration.Database.Password);

        var roleSql = roleExists
            ? $"ALTER ROLE {roleName} WITH LOGIN PASSWORD '{passwordLiteral}';"
            : $"CREATE ROLE {roleName} LOGIN PASSWORD '{passwordLiteral}';";

        await using var roleCommand = new NpgsqlCommand(roleSql, connection);
        await roleCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnsureDatabaseAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var dbExistsCommand = new NpgsqlCommand(
            "SELECT 1 FROM pg_database WHERE datname = @db_name;",
            connection);

        dbExistsCommand.Parameters.AddWithValue("db_name", configuration.Database.Database);

        var dbExists = await dbExistsCommand.ExecuteScalarAsync(cancellationToken) is not null;
        if (dbExists)
        {
            return;
        }

        var dbName = EnsureSafeIdentifier(configuration.Database.Database, nameof(configuration.Database.Database));
        var owner = EnsureSafeIdentifier(configuration.Database.Username, nameof(configuration.Database.Username));

        await using var createDbCommand = new NpgsqlCommand($"CREATE DATABASE {dbName} OWNER {owner};", connection);
        await createDbCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task GrantDatabasePrivilegesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        var dbName = EnsureSafeIdentifier(configuration.Database.Database, nameof(configuration.Database.Database));
        var roleName = EnsureSafeIdentifier(configuration.Database.Username, nameof(configuration.Database.Username));

        await using var grantDbCommand = new NpgsqlCommand(
            $"GRANT ALL PRIVILEGES ON DATABASE {dbName} TO {roleName};",
            connection);

        await grantDbCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnsureSchemaPrivilegesAsync(CancellationToken cancellationToken)
    {
        var roleName = EnsureSafeIdentifier(configuration.Database.Username, nameof(configuration.Database.Username));
        var dbName = EnsureSafeIdentifier(configuration.Database.Database, nameof(configuration.Database.Database));

        var adminBuilder = new NpgsqlConnectionStringBuilder(configuration.Database.BuildAdminConnectionString())
        {
            Database = configuration.Database.Database
        };

        await using var targetDbAdminConnection = new NpgsqlConnection(adminBuilder.ConnectionString);
        await targetDbAdminConnection.OpenAsync(cancellationToken);

        var commands = new[]
        {
            $"GRANT CONNECT ON DATABASE {dbName} TO {roleName};",
            $"GRANT USAGE, CREATE ON SCHEMA public TO {roleName};",
            $"GRANT SELECT, INSERT, UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER ON ALL TABLES IN SCHEMA public TO {roleName};",
            $"GRANT USAGE, SELECT, UPDATE ON ALL SEQUENCES IN SCHEMA public TO {roleName};",
            $"ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER ON TABLES TO {roleName};",
            $"ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT, UPDATE ON SEQUENCES TO {roleName};"
        };

        foreach (var sql in commands)
        {
            await using var command = new NpgsqlCommand(sql, targetDbAdminConnection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private async Task<(bool IsReady, string Message)> ProbeAppPrivilegesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var appConnection = new NpgsqlConnection(configuration.Database.BuildAppConnectionString());
            await appConnection.OpenAsync(cancellationToken);

            const string sql = """
                               SELECT
                                   has_schema_privilege(current_user, 'public', 'USAGE'),
                                   has_schema_privilege(current_user, 'public', 'CREATE'),
                                   CASE
                                       WHEN EXISTS (
                                           SELECT 1
                                           FROM information_schema.tables
                                           WHERE table_schema = 'public'
                                             AND table_name = '__EFMigrationsHistory')
                                       THEN has_table_privilege(
                                           current_user,
                                           'public."__EFMigrationsHistory"',
                                           'SELECT,INSERT,UPDATE,DELETE')
                                       ELSE TRUE
                                   END;
                               """;

            await using var command = new NpgsqlCommand(sql, appConnection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return (false, "Unable to verify database permissions.");
            }

            var schemaUsage = reader.GetBoolean(0);
            var schemaCreate = reader.GetBoolean(1);
            var migrationTableAccess = reader.GetBoolean(2);

            if (schemaUsage && schemaCreate && migrationTableAccess)
            {
                return (true, string.Empty);
            }

            return (false, "App user permissions are incomplete. Granting permissions is required.");
        }
        catch (NpgsqlException exception)
        {
            return (false, BuildAppFailureMessage(exception));
        }
        catch (Exception exception)
        {
            return (false, $"Unable to verify app permissions: {exception.Message}");
        }
    }

    private static string EnsureSafeIdentifier(string value, string parameterName)
    {
        if (!Regex.IsMatch(value, "^[a-zA-Z_][a-zA-Z0-9_]*$"))
        {
            throw new InvalidOperationException(
                $"Invalid PostgreSQL identifier in {parameterName}. Allowed pattern: letters, numbers, underscore.");
        }

        return $"\"{value}\"";
    }

    private static string EscapeSqlLiteral(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }

    private string BuildAdminFailureMessage(NpgsqlException exception)
    {
        return exception.SqlState switch
        {
            "28P01" => "Admin credentials are invalid.",
            "3D000" => $"Admin database '{configuration.Database.AdminDatabase}' was not found.",
            "42501" => "Admin user does not have enough privileges to create role/database.",
            "08000" or "08001" or "08006" => $"Cannot reach PostgreSQL server {configuration.Database.Host}:{configuration.Database.Port}.",
            _ => $"PostgreSQL admin connection failed: {exception.Message}"
        };
    }

    private string BuildAppFailureMessage(NpgsqlException exception)
    {
        return exception.SqlState switch
        {
            "28P01" => "App credentials are invalid. Check App Username/App Password.",
            "3D000" => $"Database '{configuration.Database.Database}' does not exist.",
            "42501" => "App user does not have enough permissions on the target database.",
            "08000" or "08001" or "08006" => $"Cannot reach PostgreSQL server {configuration.Database.Host}:{configuration.Database.Port}.",
            _ => $"PostgreSQL app connection failed: {exception.Message}"
        };
    }
}
