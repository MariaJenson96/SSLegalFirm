using CourtDiary.Core.Models;
using CourtDiary.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace CourtDiary.Data.Tests;

/// <summary>
/// Deploys the real schema and stored procedures into a throwaway database. Set COURTDIARY_TEST_SQL to a SQL Server
/// connection string (no database name needed), for example a SQL Server container. Without it the tests are skipped.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public static readonly string? Server = Environment.GetEnvironmentVariable("COURTDIARY_TEST_SQL");
    private readonly string _dbName = "CourtDiary_Test_" + Guid.NewGuid().ToString("N")[..8];
    public SqlConnectionFactory Db { get; private set; } = default!;
    public string ConnectionString { get; private set; } = "";

    public async ValueTask InitializeAsync()
    {
        if (Server is null) return;
        ConnectionString = new SqlConnectionStringBuilder(Server) { InitialCatalog = _dbName }.ConnectionString;
        var scripts = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../db/CourtDiary.Database"));
        await DatabaseDeployer.DeployAsync(ConnectionString, scripts, createDatabase: true, _ => { });
        Db = new SqlConnectionFactory(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:CourtDiary"] = ConnectionString }).Build());
    }

    public async ValueTask DisposeAsync()
    {
        if (Server is null) return;
        SqlConnection.ClearAllPools();
        await using var c = new SqlConnection(new SqlConnectionStringBuilder(Server) { InitialCatalog = "master" }.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new SqlCommand($"ALTER DATABASE [{_dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_dbName}];", c);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Creates a user through the real OTP procedures and returns it.</summary>
    public async Task<SignedInUser> NewUserAsync()
    {
        var auth = new AuthRepository(Db);
        var mobile = "9" + Random.Shared.NextInt64(100_000_000, 999_999_999);
        await auth.CreateOtpAsync(mobile, "123456", CancellationToken.None);
        return await auth.VerifyOtpAsync(mobile, "123456", "test", CancellationToken.None);
    }

    public static void SkipIfNoServer() => Assert.SkipWhen(Server is null, "Set COURTDIARY_TEST_SQL to run database tests.");
}

[CollectionDefinition("db")]
public sealed class DbCollection : ICollectionFixture<DatabaseFixture>;
