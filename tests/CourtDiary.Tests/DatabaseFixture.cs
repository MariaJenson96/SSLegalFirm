using CourtDiary.Web.Database;
using CourtDiary.Web.Models;
using CourtDiary.Web.Services;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace CourtDiary.Tests;

// Creates a throwaway database with the real tables and stored procedures, and drops it at the end.
// Set COURTDIARY_TEST_SQL to a SQL Server connection string (no database name needed).
// Without it the database tests are skipped.
public class DatabaseFixture : IAsyncLifetime
{
    public static readonly string? Server = Environment.GetEnvironmentVariable("COURTDIARY_TEST_SQL");

    private readonly string _databaseName = "CourtDiary_Test_" + Guid.NewGuid().ToString("N").Substring(0, 8);

    public string ConnectionString { get; private set; } = "";
    public SqlConnectionFactory Db { get; private set; } = default!;

    // Remembers the last OTP "sent", so tests can sign in.
    public TestSmsSender Sms { get; } = new TestSmsSender();

    public static void SkipIfNoServer()
    {
        Assert.SkipWhen(Server == null, "Set COURTDIARY_TEST_SQL to run database tests.");
    }

    public async ValueTask InitializeAsync()
    {
        if (Server == null)
            return;

        ConnectionString = new SqlConnectionStringBuilder(Server) { InitialCatalog = _databaseName }.ConnectionString;
        await new DatabaseMigrator(ConnectionString).MigrateAsync(createDatabase: true);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:CourtDiary"] = ConnectionString })
            .Build();
        Db = new SqlConnectionFactory(config);
    }

    public async ValueTask DisposeAsync()
    {
        if (Server == null)
            return;

        SqlConnection.ClearAllPools();
        var master = new SqlConnectionStringBuilder(Server) { InitialCatalog = "master" }.ConnectionString;
        using var conn = new SqlConnection(master);
        await conn.OpenAsync();
        using var cmd = new SqlCommand(
            "ALTER DATABASE [" + _databaseName + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [" + _databaseName + "];", conn);
        await cmd.ExecuteNonQueryAsync();
    }

    public AuthService Auth()
    {
        return new AuthService(Db, Sms, Options.Create(new CourtDiaryOptions()));
    }

    // Signs up a new user through the real OTP procedures.
    public async Task<SignedInUser> NewUserAsync()
    {
        var mobile = "9" + Random.Shared.NextInt64(100000000, 999999999);
        var auth = Auth();
        await auth.RequestOtpAsync(mobile, CancellationToken.None);
        return await auth.VerifyAsync(mobile, Sms.LastCode, consent: true, CancellationToken.None);
    }
}

public class TestSmsSender : ISmsSender
{
    public string LastCode { get; private set; } = "";

    public Task SendOtpAsync(string mobile, string code, CancellationToken ct)
    {
        LastCode = code;
        return Task.CompletedTask;
    }
}

[CollectionDefinition("db")]
public class DbCollection : ICollectionFixture<DatabaseFixture>
{
}
