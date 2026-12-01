# SSLegalFirm: Court Diary Web

A browser-based legal diary for Indian advocates: cases, hearings, next dates, tasks, the 8:00 AM daily list,
search, CSV export, and the **Court Diary** menu (High Court, District Court, Notes).

It is a **monolith**: one ASP.NET Core project (Blazor, Interactive Server) and one SQL Server database.

- Pages call services. Each service runs its **SQL Server stored procedures through ADO.NET**
  (`Microsoft.Data.SqlClient`). No Web API, no Entity Framework.
- Sign-in with **mobile number + OTP**, then a cookie.
- Theme: black `#010101`, white `#FFFFFF`, gold `#C6A054`.

## Run it locally

You need the .NET 10 SDK and SQL Server: LocalDB (comes with Visual Studio), SQL Express or a full SQL Server.

1. Put your SQL Server in `src/CourtDiary.Web/appsettings.Development.json`, for example:

   ```json
   "CourtDiary": "Server=(localdb)\\MSSQLLocalDB;Database=CourtDiary;Trusted_Connection=True;TrustServerCertificate=True"
   ```

2. Open `CourtDiary.slnx` in Visual Studio, pick the **http** profile and press F5. Or:

   ```bash
   dotnet run --project src/CourtDiary.Web --launch-profile http
   ```

The app creates the `CourtDiary` database if it is missing and applies any new migrations when it starts.
Open <http://localhost:5080>.

- No SMS is sent in Development: the 6-digit code is shown on the "Enter the code" page and in the log.
- The number `9000000009` becomes Admin when it signs in (`CourtDiary:AdminMobiles`).
- Daily-list emails are saved as HTML files in `src/CourtDiary.Web/App_Data/mail`.

## Project layout

```
CourtDiary.slnx
└─ src/CourtDiary.Web/
   ├─ Program.cs              startup: services, sign-in cookie, security headers, /health
   ├─ Components/             Razor pages and layout
   │  ├─ Pages/               Today, Cases, CaseEdit, CaseDetail, Calendar, Tasks, Profile, CourtLevelCases, Admin
   │  ├─ Account/             SignIn, VerifyOtp, SignOut
   │  ├─ Static/              PrintDay, Privacy, Terms
   │  ├─ Layout/              MainLayout, CourtDiaryMenu, NotesDialog, ToastHost, ReconnectModal
   │  └─ Shared/              small reusable components
   ├─ Models/                 plain classes: cases, hearings, tasks, notes, users
   ├─ Forms/                  form classes with validation
   ├─ Services/               CaseService, HearingService, TaskService, NoteService, AuthService, ... (call the stored procedures)
   ├─ Database/               connection helper, migrator
   │  └─ Scripts/             Migrations/, StoredProcedures/, Security/
   ├─ BackgroundJobs/         daily list email, task reminders, nightly clean-up
   ├─ Infrastructure/         sign-in checks, SMS and email senders, toasts
   └─ wwwroot/                css, js, fonts, sounds
```

## Database migrations

| Folder | When it runs |
|---|---|
| `Database/Scripts/Migrations/` | Once per database, in name order. Recorded in `dbo.SchemaVersions`. |
| `Database/Scripts/StoredProcedures/` | Every time (`CREATE OR ALTER`), so just edit the file. |
| `Database/Scripts/Security/` | Every time (safe to repeat). |

**To change the schema**, add the next numbered file, for example `0005_AddCaseFees.sql`, and start the app.
Never edit a migration that has already run; add a new one instead.

```sql
-- 0005_AddCaseFees.sql
ALTER TABLE dbo.Cases ADD FeeAmount decimal(12, 2) NULL;
GO
```

**In production** `Database:MigrateOnStartup` is `false`, because the app's database login should only be allowed
to run stored procedures. Before deploying a new version, run the app once with `--migrate` and an admin login.
It updates the database and exits:

```bash
dotnet run --project src/CourtDiary.Web -- --migrate --ConnectionStrings:CourtDiary="<admin connection string>"
```

## Features

| Area | What it does |
|---|---|
| Sign-in | OTP (5-minute codes, 5 per hour, 15-minute lock after 5 wrong codes), consent for new numbers, "Keep me signed in" for 30 days, "Sign out everywhere" |
| Cases | Create and edit with parties, CNR check, duplicate check, custom courts, case notes, dispose, archive, delete |
| Hearings | Record proceedings and set the next date in one step, history, postpone/advance, shift a whole day, "Date awaited" |
| Today and calendar | Today's hearings by court, pending matters, month calendar with counts, A4 print list |
| Tasks | Due date and time, linked case, reminder with sound while the app is open |
| Daily list | Email at the user's time (default 8:00 AM IST), optional evening "tomorrow's list" |
| Search and export | Search by case number, CNR, party or court; filters; CSV download |
| Court Diary menu | High Court and District Court lists, and a Notes popup available on every page |
| Admin | Stats, user lookup, court list |

## Before production

- **SMS:** `Infrastructure/SmsSender.cs` only logs the code. Add the call to your DLT-registered SMS provider there.
- **Email:** set `Email:SmtpHost`, `SmtpUser` and `SmtpPassword` in the settings.
- **Database login:** give the app's login only `EXECUTE` through the `app_executor` role
  (`Database/Scripts/Security`).
- **Sign-in keys** are kept in `App_Data/keys`. If you run more than one server, store them somewhere shared.
- **Connection string:** replace the placeholder in `appsettings.json`, or set it in your host's settings.
