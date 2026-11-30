# SSLegalFirm: Court Diary Web

A browser-based legal diary for Indian advocates: cases, hearings, next dates, tasks, the 8:00 AM daily list,
search, CSV export, and the **Court Diary** menu (High Court, District Court, Notes).

Built as specified in *Court Diary Web: Web Application Document (Blazor + SQL Server)*:

- **.NET 10 Blazor Web App, Interactive Server** render mode. Razor components call C# services in-process.
- **One project, no Web API, no Entity Framework.** Pages call services, and each service runs its
  **SQL Server stored procedures through ADO.NET** (`Microsoft.Data.SqlClient`) with typed parameters.
- Sign-in with **mobile number + OTP**, then a cookie (own `Users` table, not ASP.NET Core Identity).
- Theme: black `#010101`, white `#FFFFFF`, gold `#C6A054`, with the contrast-safe derived tokens from section 6.

| Desktop | Phone |
|---|---|
| ![Today](docs/screenshots/today-desktop.png) | ![Today on phone](docs/screenshots/today-phone.png) |
| ![Notes popup](docs/screenshots/notes.png) | ![Calendar](docs/screenshots/calendar.png) |

## Run it locally

You need the .NET 10 SDK and SQL Server: LocalDB (comes with Visual Studio), SQL Express, a full SQL Server, or Docker.

1. Put your SQL Server in `src/CourtDiary.Web/appsettings.Development.json`, for example:

   ```json
   "CourtDiary": "Server=(localdb)\\MSSQLLocalDB;Database=CourtDiary;Trusted_Connection=True;TrustServerCertificate=True"
   ```

2. Run the app (in Visual Studio pick the **http** profile and press F5):

   ```bash
   dotnet run --project src/CourtDiary.Web --launch-profile http
   ```

**That's all for the database.** When the app starts in Development it creates the `CourtDiary` database if it is
missing and applies any new migrations (`Database:MigrateOnStartup` is `true` in `appsettings.Development.json`).
The log shows what it did, for example `Applied migration 0001_CreateTables.sql` or `Database is up to date`.

Open <http://localhost:5080>. In Development there is no SMS provider: the 6-digit code is shown on the
verify page and written to the log. The number `9000000009` becomes Admin when it signs in
(`CourtDiary:AdminMobiles` in `appsettings.Development.json`). Daily-list emails are written as HTML files to
`src/CourtDiary.Web/App_Data/mail`, and a development VAPID key pair for web push is generated in `App_Data`.

## Database migrations

The scripts live in `src/CourtDiary.Web/Database/Scripts` and are built into the app:

| Folder | When it runs |
|---|---|
| `Migrations/` | Once per database, in name order. Each applied script is recorded in `dbo.SchemaVersions`. |
| `StoredProcedures/` | Every time (`CREATE OR ALTER`), so just edit the file. |
| `Security/` | Every time (safe to repeat). |

**To change the schema**, add a new file to `Migrations/` with the next number, for example
`0004_AddCaseFees.sql`, and start the app. Never edit a migration that has already run: add a new one instead.
See `src/CourtDiary.Web/Database/README.md` for an example.

**In production** the app's database user can only run stored procedures, so `MigrateOnStartup` is `false` in
`appsettings.json`. Before deploying a new version, run the app once with `--migrate` and an admin login.
It creates the database if needed, applies new migrations and exits:

```bash
dotnet run --project src/CourtDiary.Web -- --migrate --ConnectionStrings:CourtDiary="<admin connection string>"
```

On a server you can run the published app the same way: `CourtDiary.Web.exe --migrate`.

## Tests

```bash
dotnet test
```

`tests/CourtDiary.Tests` has two kinds of tests:

- Plain unit tests: date rules, phone rules, IST handling, form validation, calendar grid, digest formatting.
- Database tests: the services **and stored procedures against a real SQL Server**: migrations, OTP lock-out,
  consent, parties, two-user data isolation (ID guessing), RowVersion concurrency, error 50001,
  court-level views, bulk shift, CSV export (UTF-8 BOM, formula-injection escaping), account erasure, reminder
  claiming, and digest send-once. Each run creates a throwaway database and drops it. They are skipped unless you set:

```bash
export COURTDIARY_TEST_SQL="Server=localhost,1433;User Id=sa;Password=CourtDiary!Dev2026;TrustServerCertificate=True"
```

- `tests/e2e/smoke.js`: Playwright browser walk-through against a running Development instance (sign-in, add cases,
  record proceedings, Court Diary menu incl. keyboard, Notes popup, search, tasks, CSV download, print, phone layout, sign-out).

## Solution layout

```
CourtDiary.slnx
├─ src/
│  └─ CourtDiary.Web/        The whole app (one project)
│     ├─ Models/              Plain classes: cases, hearings, tasks, notes, users
│     ├─ Forms/               Form classes with validation rules
│     ├─ Services/            CaseService, HearingService, TaskService, NoteService, AuthService, ... (they call the stored procedures)
│     ├─ Database/            SqlConnectionFactory, Db helpers, DatabaseMigrator
│     │  └─ Scripts/          Migrations/ (tables, PartyList type, seed courts), StoredProcedures/ (46), Security/
│     ├─ Components/Layout/   MainLayout, CourtDiaryMenu, NotesDialog, ToastHost, ReconnectModal, AuthLayout
│     ├─ Components/Pages/    Today, Cases, CaseEdit, CaseDetail, Calendar, Tasks, Profile, CourtLevelCases, Admin
│     ├─ Components/Account/  SignIn, VerifyOtp, SignOut (static rendering)
│     ├─ Components/Static/   PrintDay, Privacy, Terms (static rendering)
│     ├─ Components/Shared/   CdBadge, CdDateField, CdModal, HearingCard, CaseListView, RecordProceedingsDialog, Pager
│     ├─ BackgroundJobs/      DigestJob, TaskReminderJob, PurgeJob (PeriodicTimer + sp_getapplock, 3 retries)
│     ├─ Infrastructure/      cookie auth + revalidation, SMS/email/web-push senders, security headers, health check
│     └─ wwwroot/             css/theme.css, js/app.js, service-worker.js, manifest, self-hosted fonts, icons, sounds
├─ tests/                    CourtDiary.Tests (xUnit v3), e2e/smoke.js
└─ docs/screenshots/
```

Pages call services, and services call the stored procedures. A page never opens a `SqlConnection` itself;
each service method opens a pooled connection, runs one procedure and closes it.
The signed-in `UserId` comes only from the auth cookie and is passed to every procedure as `@UserId`.

## What is implemented

**All 23 Must requirements and the Court Diary menu (FR-29 to FR-33)**, plus most Should/Could items:

| Area | Notes |
|---|---|
| Sign-in (FR-01) | OTP hashed with a random salt (SHA-256) in SQL, 5-minute expiry, 5 codes/number/hour, lock for 15 min after 5 wrong codes, per-IP rate limit on sign-in posts, consent box for new numbers, "Keep me signed in" 30 days sliding, security-stamp revalidation every 30 min ("Sign out everywhere") |
| Cases (FR-04–08) | Create/edit with parties as a table-valued parameter, CNR check, duplicate guard, custom courts, case notes, dispose, archive, soft delete |
| Hearings (FR-09–13) | Record proceedings + next date + next stage in one transaction; history newest first; postpone/advance; bulk shift a whole date; "Date awaited" filter and badge |
| Dashboard (FR-14–17) | Today grouped by court with counts, pending matters, month calendar with counts, A4 print list |
| Tasks & reminders (FR-18–19) | Due date/time in IST, linked case; reminder by web push and in-app toast with sound |
| Notifications (FR-20–21, 26) | Daily list by email + push at the user's time (default 8:00 IST), optional evening "tomorrow's list", channel and sound settings |
| Search & export (FR-22–24) | Search by case number, CNR, client/party, court; filters by view, court, case type; CSV streamed through JS interop (no endpoint) |
| Court Diary menu (FR-29–33) | Top-right dropdown on every page, keyboard and screen-reader support; High Court / District Court views from one component; global Notes popup (10,000 chars, any language, Ctrl+S, draft every 5 s, "Discard changes?") |
| PWA, admin, shortcuts (FR-25, 27, 28) | Manifest, icons, service worker; admin stats, support lookup, court master; `N` new case, `/` search |
| Non-functional | Branded reconnect banner; drafts in browser storage; CSP `script-src 'self'`, HSTS, `nosniff`, `frame-ancestors 'none'`; HttpOnly/SameSite=Lax cookie; `/health`; DPDP privacy notice, consent version, erasure; no third-party CDN |

## Before production

These parts of the document need your accounts or infrastructure and are stubbed or simplified:

- **SMS provider:** `DevSmsSender` only logs the code. Implement `ISmsSender` for your DLT-registered provider.
  The email-OTP fallback is not built yet.
- **Email:** set `Email:SmtpHost` etc. (or swap in Azure Communication Services behind `IEmailSender`).
- **Web push:** set `Push:PublicKey` / `Push:PrivateKey` (VAPID) from Key Vault.
- **Data Protection keys** are persisted to a folder; for multiple App Service instances use Blob Storage + Key Vault.
- **Database project:** the schema ships as numbered migration scripts + a small migrator instead of an SDK-style `.sqlproj`/DACPAC,
  and tests are xUnit integration tests instead of tSQLt. bUnit tests, `.resx` localization, GitHub Actions and
  Azure SignalR Service are not included.
- Grant the app's database user only `EXECUTE` via the `app_executor` role in `src/CourtDiary.Web/Database/Scripts/Security`.
- Application Insights switches on when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set.
