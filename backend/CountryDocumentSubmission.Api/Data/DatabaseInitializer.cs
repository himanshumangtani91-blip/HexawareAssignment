using System.Data;
using CountryDocumentSubmission.Api.Data.Scaffolded;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CountryDocumentSubmission.Api.Data;

/// <summary>
/// Configuration options bound from the <c>Database</c> section in <c>appsettings.json</c>.
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    public string DatabaseName { get; set; } = string.Empty;
    public string DataDirectory { get; set; } = "App_Data";
    public string SchemaScriptPath { get; set; } = "database/schema.sql";
    public string SeedScriptPath { get; set; } = "database/seed.sql";
    public bool AutoInitialize { get; set; } = true;
}

/// <summary>
/// Database-First initializer for SQL Server LocalDB (<c>.mdf</c>).
/// Creates the local <c>.mdf</c> database file on first run if missing, then applies
/// the authoritative T-SQL scripts configured in <c>appsettings.json</c>.
/// </summary>
public static class DatabaseInitializer
{
    public static string ResolveConnectionString(
        string rawConnectionString,
        DatabaseOptions options,
        string contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured in appsettings.json.");
        }

        var configuredDataDir = string.IsNullOrWhiteSpace(options.DataDirectory)
            ? "App_Data"
            : options.DataDirectory;

        var dataDirectory = Path.IsPathRooted(configuredDataDir)
            ? Path.GetFullPath(configuredDataDir)
            : Path.GetFullPath(Path.Combine(contentRootPath, configuredDataDir));
        Directory.CreateDirectory(dataDirectory);

        var expanded = rawConnectionString.Replace("|DataDirectory|", dataDirectory, StringComparison.OrdinalIgnoreCase);
        var csb = new SqlConnectionStringBuilder(expanded);

        if (string.IsNullOrWhiteSpace(csb.InitialCatalog))
        {
            if (string.IsNullOrWhiteSpace(options.DatabaseName))
            {
                throw new InvalidOperationException(
                    "Database name must be configured via Database:DatabaseName or Initial Catalog in ConnectionStrings:DefaultConnection.");
            }

            csb.InitialCatalog = options.DatabaseName;
        }

        if (!string.IsNullOrWhiteSpace(csb.AttachDBFilename) && !Path.IsPathRooted(csb.AttachDBFilename))
        {
            csb.AttachDBFilename = Path.GetFullPath(Path.Combine(contentRootPath, csb.AttachDBFilename));
        }

        if (!string.IsNullOrWhiteSpace(csb.AttachDBFilename))
        {
            var mdfDir = Path.GetDirectoryName(csb.AttachDBFilename);
            if (!string.IsNullOrWhiteSpace(mdfDir))
            {
                Directory.CreateDirectory(mdfDir);
            }
        }

        return csb.ToString();
    }

    public static async Task InitializeAsync(
        AppDbContext dbContext,
        DatabaseOptions options,
        CancellationToken cancellationToken = default)
    {
        var connectionString = dbContext.Database.GetConnectionString()
            ?? throw new InvalidOperationException("Database connection string is not configured.");

        await EnsureDatabaseExistsAsync(connectionString, options.DatabaseName, cancellationToken);

        var runtimeCsb = new SqlConnectionStringBuilder(connectionString)
        {
            AttachDBFilename = string.Empty
        };

        var schemaPath = ResolveScriptPath(options.SchemaScriptPath);
        var seedPath = ResolveScriptPath(options.SeedScriptPath);

        if (!File.Exists(schemaPath))
        {
            throw new FileNotFoundException($"Database schema script not found at '{schemaPath}'.", schemaPath);
        }

        if (!File.Exists(seedPath))
        {
            throw new FileNotFoundException($"Database seed script not found at '{seedPath}'.", seedPath);
        }

        var schemaSql = await File.ReadAllTextAsync(schemaPath, cancellationToken);
        var seedSql = await File.ReadAllTextAsync(seedPath, cancellationToken);

        var connection = dbContext.Database.GetDbConnection();
        connection.ConnectionString = runtimeCsb.ToString();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var schemaCmd = connection.CreateCommand();
            schemaCmd.CommandText = schemaSql;
            await schemaCmd.ExecuteNonQueryAsync(cancellationToken);

            await using var seedCmd = connection.CreateCommand();
            seedCmd.CommandText = seedSql;
            await seedCmd.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static string ResolveScriptPath(string configuredPath)
    {
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            throw new InvalidOperationException("Database script path must be configured in appsettings.json.");
        }

        return Path.IsPathRooted(configuredPath)
            ? Path.GetFullPath(configuredPath)
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configuredPath));
    }

    private static async Task EnsureDatabaseExistsAsync(
        string connectionString,
        string? configuredDatabaseName,
        CancellationToken cancellationToken)
    {
        var csb = new SqlConnectionStringBuilder(connectionString);
        var dbName = !string.IsNullOrWhiteSpace(csb.InitialCatalog)
            ? csb.InitialCatalog
            : configuredDatabaseName;

        if (string.IsNullOrWhiteSpace(dbName))
        {
            throw new InvalidOperationException(
                "Database name must be configured via Database:DatabaseName or Initial Catalog in ConnectionStrings:DefaultConnection.");
        }

        var mdfPath = csb.AttachDBFilename;

        var masterCsb = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master",
            AttachDBFilename = string.Empty
        };

        await using var masterConn = new SqlConnection(masterCsb.ToString());
        await masterConn.OpenAsync(cancellationToken);

        var escapedDbName = dbName.Replace("]", "]]", StringComparison.Ordinal);

        if (!string.IsNullOrWhiteSpace(mdfPath) && File.Exists(mdfPath))
        {
            var escapedMdf = mdfPath.Replace("'", "''", StringComparison.Ordinal);
            var escapedLogical = dbName.Replace("'", "''", StringComparison.Ordinal);

            await using var findCmd = masterConn.CreateCommand();
            findCmd.CommandText = $"SELECT TOP (1) d.name FROM sys.databases d JOIN sys.master_files mf ON mf.database_id = d.database_id WHERE mf.type = 0 AND LOWER(mf.physical_name) = LOWER(N'{escapedMdf}')";
            var registeredName = await findCmd.ExecuteScalarAsync(cancellationToken) as string;

            if (!string.IsNullOrWhiteSpace(registeredName))
            {
                if (!string.Equals(registeredName, dbName, StringComparison.OrdinalIgnoreCase))
                {
                    await DetachOrDropExistingAsync(masterConn, escapedDbName, escapedLogical, cancellationToken);

                    var escapedRegisteredName = registeredName.Replace("]", "]]", StringComparison.Ordinal);
                    await using var renameCmd = masterConn.CreateCommand();
                    renameCmd.CommandText = $"ALTER DATABASE [{escapedRegisteredName}] MODIFY NAME = [{escapedDbName}]";
                    await renameCmd.ExecuteNonQueryAsync(cancellationToken);
                }

                return;
            }

            // The .mdf exists at the target path (e.g. after moving or cloning the repo) but is not attached in LocalDB.
            // Detach any stale registration for the same database name, then attach this .mdf file.
            await DetachOrDropExistingAsync(masterConn, escapedDbName, escapedLogical, cancellationToken);

            var ldfPath = Path.ChangeExtension(mdfPath, ".ldf");
            await using var attachCmd = masterConn.CreateCommand();
            if (File.Exists(ldfPath))
            {
                var escapedLdf = ldfPath.Replace("'", "''", StringComparison.Ordinal);
                attachCmd.CommandText = $"""
                    CREATE DATABASE [{escapedDbName}]
                        ON (FILENAME = N'{escapedMdf}'),
                           (FILENAME = N'{escapedLdf}')
                        FOR ATTACH;
                    """;
            }
            else
            {
                attachCmd.CommandText = $"""
                    CREATE DATABASE [{escapedDbName}]
                        ON (FILENAME = N'{escapedMdf}')
                        FOR ATTACH_REBUILD_LOG;
                    """;
            }

            await attachCmd.ExecuteNonQueryAsync(cancellationToken);
            return;
        }

        if (!string.IsNullOrWhiteSpace(mdfPath))
        {
            var mdfDir = Path.GetDirectoryName(mdfPath);
            if (!string.IsNullOrWhiteSpace(mdfDir))
            {
                Directory.CreateDirectory(mdfDir);
            }

            var ldfPath = Path.ChangeExtension(mdfPath, ".ldf");
            var escapedMdf = mdfPath.Replace("'", "''", StringComparison.Ordinal);
            var escapedLdf = ldfPath.Replace("'", "''", StringComparison.Ordinal);
            var escapedLogical = dbName.Replace("'", "''", StringComparison.Ordinal);

            await DetachOrDropExistingAsync(masterConn, escapedDbName, escapedLogical, cancellationToken);

            await using var createCmd = masterConn.CreateCommand();
            createCmd.CommandText = $"""
                CREATE DATABASE [{escapedDbName}]
                    ON (NAME = N'{escapedLogical}', FILENAME = N'{escapedMdf}')
                    LOG ON (NAME = N'{escapedLogical}_log', FILENAME = N'{escapedLdf}');
                """;
            await createCmd.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            var escapedLogical = dbName.Replace("'", "''", StringComparison.Ordinal);
            await using var createCmd = masterConn.CreateCommand();
            createCmd.CommandText = $"""
                IF DB_ID(N'{escapedLogical}') IS NULL
                BEGIN
                    CREATE DATABASE [{escapedDbName}];
                END;
                """;
            await createCmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task DetachOrDropExistingAsync(
        SqlConnection masterConn,
        string escapedDbName,
        string escapedLogical,
        CancellationToken cancellationToken)
    {
        await using var cmd = masterConn.CreateCommand();
        cmd.CommandText = $"""
            IF DB_ID(N'{escapedLogical}') IS NOT NULL
            BEGIN
                BEGIN TRY
                    IF DATABASEPROPERTYEX(N'{escapedLogical}', 'Status') = 'ONLINE'
                        ALTER DATABASE [{escapedDbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    EXEC sp_detach_db @dbname = N'{escapedLogical}', @skipchecks = 'true';
                END TRY
                BEGIN CATCH
                    IF DB_ID(N'{escapedLogical}') IS NOT NULL
                        DROP DATABASE [{escapedDbName}];
                END CATCH
            END;
            """;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
