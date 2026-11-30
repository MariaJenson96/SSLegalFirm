// Creates or updates the Court Diary database from the scripts in db/CourtDiary.Database.
// The scripts can be run again safely, so run this on every release.
//
// Usage:
//   dotnet run --project db/CourtDiary.DbDeploy -- "<connection string>" [--create] [--scripts <folder>]

string? connectionString = null;
string? scriptsFolder = null;
bool createDatabase = false;

for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--create")
        createDatabase = true;
    else if (args[i] == "--scripts" && i + 1 < args.Length)
        scriptsFolder = args[++i];
    else
        connectionString = args[i];
}

connectionString ??= Environment.GetEnvironmentVariable("COURTDIARY_DB");
if (connectionString == null)
{
    Console.WriteLine("Pass the connection string as the first argument (or set COURTDIARY_DB).");
    return 1;
}

scriptsFolder ??= DatabaseDeployer.FindScriptsFolder();
await DatabaseDeployer.DeployAsync(connectionString, scriptsFolder, createDatabase, Console.WriteLine);
return 0;
