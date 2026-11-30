using CourtDiary.Web.Database;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Tests;

[Collection("db")]
public class MigrationTests
{
    private readonly DatabaseFixture fx;

    public MigrationTests(DatabaseFixture fx)
    {
        this.fx = fx;
    }

    [Fact]
    public void Scripts_are_embedded_in_order()
    {
        var migrations = DatabaseMigrator.GetScripts("Migrations").Select(s => s.Name).ToList();
        Assert.Equal(["0001_CreateTables.sql", "0002_CreatePartyListType.sql", "0003_SeedSystemCourts.sql"], migrations.Take(3));
        Assert.Equal(46, DatabaseMigrator.GetScripts("StoredProcedures").Count);
    }

    [Fact]
    public async Task Running_again_applies_nothing_and_records_each_migration_once()
    {
        DatabaseFixture.SkipIfNoServer();
        var ct = TestContext.Current.CancellationToken;
        var migrator = new DatabaseMigrator(fx.ConnectionString);

        var applied = await migrator.MigrateAsync(createDatabase: false, ct);
        Assert.Empty(applied);   // the fixture already migrated this database

        using var conn = new SqlConnection(fx.ConnectionString);
        await conn.OpenAsync(ct);
        using var cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.SchemaVersions", conn);
        Assert.Equal(DatabaseMigrator.GetScripts("Migrations").Count, (int)(await cmd.ExecuteScalarAsync(ct))!);
    }

    [Fact]
    public async Task Old_database_without_SchemaVersions_is_upgraded_safely()
    {
        DatabaseFixture.SkipIfNoServer();
        var ct = TestContext.Current.CancellationToken;

        // Simulate a database made by the old deploy tool: tables exist but there is no SchemaVersions table.
        using (var conn = new SqlConnection(fx.ConnectionString))
        {
            await conn.OpenAsync(ct);
            using var drop = new SqlCommand("DROP TABLE dbo.SchemaVersions", conn);
            await drop.ExecuteNonQueryAsync(ct);
        }

        var applied = await new DatabaseMigrator(fx.ConnectionString).MigrateAsync(createDatabase: false, ct);
        Assert.Equal(DatabaseMigrator.GetScripts("Migrations").Count, applied.Count);
    }
}
