# Database scripts

The `.sql` files are in `Scripts/` and are built into the app.

| Folder | When it runs |
|---|---|
| `Migrations/` | Once per database, in name order. Recorded in `dbo.SchemaVersions`. |
| `StoredProcedures/` | Every time the migrator runs (`CREATE OR ALTER`). |
| `Security/` | Every time the migrator runs (safe to repeat). |

The migrator runs when the app starts in Development (`Database:MigrateOnStartup`), or on demand:

```bash
dotnet run --project src/CourtDiary.Web -- --migrate
```

`--migrate` creates the database if needed, applies new migrations and exits.

## Adding a migration

1. Create the next numbered file in `Scripts/Migrations/`, for example `0004_AddCaseFees.sql`.
2. Write plain T-SQL. Use `GO` on its own line between batches, like in SSMS.
3. Start the app (or run the tool). The script runs once, inside a transaction, and is recorded in `dbo.SchemaVersions`.

Example:

```sql
-- 0004_AddCaseFees.sql: fee agreed with the client for each case
ALTER TABLE dbo.Cases ADD FeeAmount decimal(12, 2) NULL;
GO
```

Then update the stored procedures that read or save the column (for example `usp_Case_Get` and `usp_Case_Save`).
They are refreshed every time, so you only edit those files.

Rules:

- Never change a migration that has already run on any database. Add a new one instead.
- Keep changes backward-compatible (add columns as `NULL` or with a default) so the old app keeps working during a deploy.
- To see what has run: `SELECT * FROM dbo.SchemaVersions ORDER BY ScriptName;`
