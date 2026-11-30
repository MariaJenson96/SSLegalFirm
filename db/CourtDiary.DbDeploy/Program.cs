// Deploys db/CourtDiary.Database to a SQL Server database: tables, types, stored procedures, seed data
// and the app_executor role. Every script is idempotent, so it can run on every release.
//
//   dotnet run --project db/CourtDiary.DbDeploy -- "<connection string>" [--create] [--scripts <folder>]
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

var cs = args.FirstOrDefault(a => !a.StartsWith("--"))
         ?? Environment.GetEnvironmentVariable("COURTDIARY_DB")
         ?? throw new ArgumentException("Pass the connection string as the first argument or set COURTDIARY_DB.");
var create = args.Contains("--create");
var scriptsArg = Array.IndexOf(args, "--scripts");
var root = scriptsArg >= 0 ? args[scriptsArg + 1] : FindScriptsFolder();

await DatabaseDeployer.DeployAsync(cs, root, create, Console.WriteLine);
return 0;

static string FindScriptsFolder()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
        var candidate = Path.Combine(dir.FullName, "db", "CourtDiary.Database");
        if (Directory.Exists(candidate)) return candidate;
        candidate = Path.Combine(dir.FullName, "CourtDiary.Database");
        if (Directory.Exists(candidate)) return candidate;
        dir = dir.Parent;
    }
    throw new DirectoryNotFoundException("Could not find db/CourtDiary.Database; pass --scripts <folder>.");
}

public static partial class DatabaseDeployer
{
    private static readonly string[] Folders = ["Tables", "Types", "StoredProcedures", "Seed", "Security"];

    public static async Task DeployAsync(string connectionString, string scriptsRoot, bool createDatabase, Action<string> log)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        if (createDatabase)
        {
            var dbName = builder.InitialCatalog;
            var master = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
            await using var mc = new SqlConnection(master.ConnectionString);
            await mc.OpenAsync();
            await using var cmd = new SqlCommand(
                $"IF DB_ID(@n) IS NULL EXEC('CREATE DATABASE [' + @n + ']')", mc);
            cmd.Parameters.AddWithValue("@n", dbName);
            await cmd.ExecuteNonQueryAsync();
            log($"Database [{dbName}] ready.");
        }

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        foreach (var folder in Folders)
        {
            var path = Path.Combine(scriptsRoot, folder);
            if (!Directory.Exists(path)) continue;
            foreach (var file in Directory.GetFiles(path, "*.sql").Order(StringComparer.Ordinal))
            {
                var sql = await File.ReadAllTextAsync(file);
                foreach (var batch in GoSeparator().Split(sql).Where(b => !string.IsNullOrWhiteSpace(b)))
                {
                    await using var cmd = new SqlCommand(batch, conn) { CommandTimeout = 120 };
                    try { await cmd.ExecuteNonQueryAsync(); }
                    catch (SqlException ex)
                    {
                        throw new InvalidOperationException($"{folder}/{Path.GetFileName(file)}: {ex.Message}", ex);
                    }
                }
                log($"  {folder}/{Path.GetFileName(file)}");
            }
        }
        log("Deploy complete.");
    }

    [GeneratedRegex(@"^\s*GO\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex GoSeparator();
}
