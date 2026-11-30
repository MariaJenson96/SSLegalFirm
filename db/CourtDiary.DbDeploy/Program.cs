// Creates or updates the Court Diary database. Use it for production or CI.
// (In Development the web app does this by itself when it starts.)
//
// Usage:
//   dotnet run --project db/CourtDiary.DbDeploy -- "<connection string>" [--create]
//
//   --create   also create the database if it does not exist

using CourtDiary.Data;

string? connectionString = null;
bool createDatabase = false;

foreach (var arg in args)
{
    if (arg == "--create")
        createDatabase = true;
    else
        connectionString = arg;
}

connectionString ??= Environment.GetEnvironmentVariable("COURTDIARY_DB");
if (connectionString == null)
{
    Console.WriteLine("Pass the connection string as the first argument (or set COURTDIARY_DB).");
    return 1;
}

var migrator = new DatabaseMigrator(connectionString, Console.WriteLine);
await migrator.MigrateAsync(createDatabase);
return 0;
