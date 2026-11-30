using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

public static class DatabaseDeployer
{
    // Run in this order: tables first, then types, procedures, seed data and permissions.
    private static readonly string[] Folders = { "Tables", "Types", "StoredProcedures", "Seed", "Security" };

    // "GO" on its own line separates batches, like in SSMS.
    private static readonly Regex GoLine = new Regex(@"^\s*GO\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    public static async Task DeployAsync(string connectionString, string scriptsFolder, bool createDatabase, Action<string> log)
    {
        if (createDatabase)
            await CreateDatabaseAsync(connectionString, log);

        using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();

        foreach (var folder in Folders)
        {
            var path = Path.Combine(scriptsFolder, folder);
            if (!Directory.Exists(path))
                continue;

            var files = Directory.GetFiles(path, "*.sql").OrderBy(f => f, StringComparer.Ordinal);
            foreach (var file in files)
            {
                var sql = await File.ReadAllTextAsync(file);
                foreach (var batch in GoLine.Split(sql))
                {
                    if (string.IsNullOrWhiteSpace(batch))
                        continue;

                    using var cmd = new SqlCommand(batch, conn);
                    cmd.CommandTimeout = 120;
                    try
                    {
                        await cmd.ExecuteNonQueryAsync();
                    }
                    catch (SqlException ex)
                    {
                        throw new Exception(folder + "/" + Path.GetFileName(file) + ": " + ex.Message, ex);
                    }
                }
                log("  " + folder + "/" + Path.GetFileName(file));
            }
        }

        log("Deploy complete.");
    }

    private static async Task CreateDatabaseAsync(string connectionString, Action<string> log)
    {
        var databaseName = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        var masterConnection = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };

        using var conn = new SqlConnection(masterConnection.ConnectionString);
        await conn.OpenAsync();

        using var cmd = new SqlCommand("IF DB_ID(@name) IS NULL EXEC('CREATE DATABASE [' + @name + ']')", conn);
        cmd.Parameters.AddWithValue("@name", databaseName);
        await cmd.ExecuteNonQueryAsync();

        log("Database [" + databaseName + "] ready.");
    }

    // Looks for db/CourtDiary.Database in the parent folders of the program.
    public static string FindScriptsFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var path = Path.Combine(dir.FullName, "db", "CourtDiary.Database");
            if (Directory.Exists(path))
                return path;

            path = Path.Combine(dir.FullName, "CourtDiary.Database");
            if (Directory.Exists(path))
                return path;

            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not find db/CourtDiary.Database. Use --scripts <folder>.");
    }
}
