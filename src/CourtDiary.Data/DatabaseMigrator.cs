using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Data;

// Creates and updates the database from the scripts in db/CourtDiary.Database.
//
//   Migrations/        Run once each, in name order. Applied scripts are recorded in dbo.SchemaVersions.
//                      To change the schema, add a new file such as 0004_AddCaseFees.sql.
//   StoredProcedures/  Run every time (CREATE OR ALTER), so just edit the file.
//   Security/          Run every time (safe to repeat).
public class DatabaseMigrator
{
    // "GO" on its own line separates batches, like in SSMS.
    private static readonly Regex GoLine = new Regex(@"^\s*GO\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    private readonly string _connectionString;
    private readonly Action<string> _log;

    public DatabaseMigrator(string connectionString, Action<string>? log = null)
    {
        _connectionString = connectionString;
        _log = log ?? (_ => { });
    }

    // Returns the names of the migrations that were applied this time.
    public async Task<List<string>> MigrateAsync(bool createDatabase, CancellationToken ct = default)
    {
        if (createDatabase)
            await CreateDatabaseIfMissingAsync(ct);

        using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        await RunAsync(conn, null, @"
            IF OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL
            CREATE TABLE dbo.SchemaVersions (
                ScriptName nvarchar(255) NOT NULL CONSTRAINT PK_SchemaVersions PRIMARY KEY,
                AppliedAt  datetime2(0)  NOT NULL CONSTRAINT DF_SchemaVersions_AppliedAt DEFAULT SYSUTCDATETIME()
            );", ct);

        var alreadyApplied = await GetAppliedMigrationsAsync(conn, ct);
        var appliedNow = new List<string>();

        // 1. New migrations, each one in its own transaction.
        foreach (var script in GetScripts("Migrations"))
        {
            if (alreadyApplied.Contains(script.Name))
                continue;

            using var transaction = conn.BeginTransaction();
            try
            {
                await RunScriptAsync(conn, transaction, script, ct);

                using var record = new SqlCommand("INSERT dbo.SchemaVersions (ScriptName) VALUES (@name)", conn, transaction);
                record.Parameters.AddWithValue("@name", script.Name);
                await record.ExecuteNonQueryAsync(ct);

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }

            appliedNow.Add(script.Name);
            _log("Applied migration " + script.Name);
        }

        // 2. Stored procedures and permissions are always brought up to date.
        int procedures = 0;
        foreach (var script in GetScripts("StoredProcedures"))
        {
            await RunScriptAsync(conn, null, script, ct);
            procedures++;
        }
        foreach (var script in GetScripts("Security"))
            await RunScriptAsync(conn, null, script, ct);

        if (appliedNow.Count == 0)
            _log("Database is up to date. " + procedures + " stored procedures refreshed.");
        else
            _log("Database updated: " + appliedNow.Count + " migration(s), " + procedures + " stored procedures.");

        return appliedNow;
    }

    private async Task CreateDatabaseIfMissingAsync(CancellationToken ct)
    {
        var databaseName = new SqlConnectionStringBuilder(_connectionString).InitialCatalog;
        if (string.IsNullOrEmpty(databaseName))
            throw new InvalidOperationException("The connection string has no Database=... name.");

        var master = new SqlConnectionStringBuilder(_connectionString) { InitialCatalog = "master" };
        using var conn = new SqlConnection(master.ConnectionString);
        await conn.OpenAsync(ct);

        using var check = new SqlCommand("SELECT DB_ID(@name)", conn);
        check.Parameters.AddWithValue("@name", databaseName);
        if (await check.ExecuteScalarAsync(ct) != DBNull.Value)
            return;

        using var create = new SqlCommand("CREATE DATABASE " + new SqlCommandBuilder().QuoteIdentifier(databaseName), conn);
        await create.ExecuteNonQueryAsync(ct);
        _log("Created database " + databaseName);
    }

    private static async Task<HashSet<string>> GetAppliedMigrationsAsync(SqlConnection conn, CancellationToken ct)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var cmd = new SqlCommand("SELECT ScriptName FROM dbo.SchemaVersions", conn);
        using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            names.Add(reader.GetString(0));
        return names;
    }

    private static async Task RunScriptAsync(SqlConnection conn, SqlTransaction? transaction, SqlScript script, CancellationToken ct)
    {
        foreach (var batch in GoLine.Split(script.Sql))
        {
            if (string.IsNullOrWhiteSpace(batch))
                continue;

            try
            {
                await RunAsync(conn, transaction, batch, ct);
            }
            catch (SqlException ex)
            {
                throw new Exception("Error in " + script.Folder + "/" + script.Name + ": " + ex.Message, ex);
            }
        }
    }

    private static async Task RunAsync(SqlConnection conn, SqlTransaction? transaction, string sql, CancellationToken ct)
    {
        using var cmd = new SqlCommand(sql, conn, transaction);
        cmd.CommandTimeout = 120;
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // Reads the .sql files embedded in this DLL (see CourtDiary.Data.csproj), sorted by name.
    public static List<SqlScript> GetScripts(string folder)
    {
        var assembly = typeof(DatabaseMigrator).Assembly;
        var prefix = "CourtDiary.Database/" + folder + "/";
        var scripts = new List<SqlScript>();

        foreach (var resource in assembly.GetManifestResourceNames())
        {
            // Resource names use "\" when built on Windows and "/" elsewhere.
            var path = resource.Replace('\\', '/');
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;

            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            scripts.Add(new SqlScript
            {
                Folder = folder,
                Name = Path.GetFileName(path),
                Sql = reader.ReadToEnd()
            });
        }

        return scripts.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
    }
}

public class SqlScript
{
    public string Folder { get; set; } = "";
    public string Name { get; set; } = "";
    public string Sql { get; set; } = "";
}
