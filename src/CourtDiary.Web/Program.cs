using System.Threading.RateLimiting;
using CourtDiary.Web.BackgroundJobs;
using CourtDiary.Web.Components;
using CourtDiary.Web.Database;
using CourtDiary.Web.Infrastructure;
using CourtDiary.Web.Models;
using CourtDiary.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;

// "--migrate" means: update the database and exit (see below). Keep it out of the normal settings.
bool migrateOnly = args.Contains("--migrate");
var builder = WebApplication.CreateBuilder(args.Where(a => a != "--migrate").ToArray());
var config = builder.Configuration;
var appDataFolder = Path.Combine(builder.Environment.ContentRootPath, "App_Data");

// Blazor (Interactive Server)
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options => options.DetailedErrors = builder.Environment.IsDevelopment());

// Sign-in cookie. Users sign in with mobile number + OTP (see Components/Account).
builder.Services.AddScoped<StampValidatingCookieEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "cd_auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.LoginPath = "/signin";
        options.LogoutPath = "/signout";
        options.AccessDeniedPath = "/";
        options.ReturnUrlParameter = "returnUrl";
        options.EventsType = typeof(StampValidatingCookieEvents);
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(CdClaims.AdminPolicy, policy => policy.RequireRole(CdClaims.AdminRole));
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, RevalidatingAuthStateProvider>();

// Keys that protect the cookie. Saved to a folder so users stay signed in after a restart.
// With more than one server, store them in Azure Blob Storage instead.
var keysFolder = config["DataProtection:KeysPath"] ?? Path.Combine(appDataFolder, "keys");
builder.Services.AddDataProtection()
    .SetApplicationName("CourtDiary")
    .PersistKeysToFileSystem(new DirectoryInfo(keysFolder));

// Limit sign-in form posts to 20 per IP address every 10 minutes.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        bool isSignInPost = HttpMethods.IsPost(context.Request.Method) && context.Request.Path.StartsWithSegments("/signin");
        if (!isSignInPost)
            return RateLimitPartition.GetNoLimiter("none");

        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0
        });
    });
});

// Database
builder.Services.AddSingleton<SqlConnectionFactory>();
builder.Services.AddSingleton<DatabaseMaintenance>();

// Services (each one calls its stored procedures directly)
builder.Services.Configure<CourtDiaryOptions>(config.GetSection(CourtDiaryOptions.Section));
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CaseService>();
builder.Services.AddScoped<CourtService>();
builder.Services.AddScoped<HearingService>();
builder.Services.AddScoped<CalendarService>();
builder.Services.AddScoped<TaskService>();
builder.Services.AddScoped<NoteService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<DigestService>();
builder.Services.AddScoped<ReminderService>();
builder.Services.AddScoped<AdminService>();

// SMS, email and in-app reminders
builder.Services.AddSingleton(config.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions());
builder.Services.AddSingleton<SmsSender>();
builder.Services.AddSingleton<EmailSender>();
builder.Services.AddSingleton<ReminderHub>();

// One per browser tab
builder.Services.AddScoped<ToastService>();
builder.Services.AddScoped<NotesState>();

// Background jobs
var jobOptions = config.GetSection("Jobs").Get<JobOptions>() ?? new JobOptions();
builder.Services.AddSingleton(jobOptions);
if (jobOptions.Enabled)
{
    builder.Services.AddHostedService<DigestJob>();
    builder.Services.AddHostedService<TaskReminderJob>();
    builder.Services.AddHostedService<PurgeJob>();
}

var app = builder.Build();

// Create or update the database:
//   - when the app starts, if Database:MigrateOnStartup is true (it is in appsettings.Development.json)
//   - or on demand with:  dotnet run -- --migrate   (updates the database and exits; use it for production)
if (migrateOnly || app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    var connectionString = app.Configuration.GetConnectionString("CourtDiary")!;
    var migrator = new DatabaseMigrator(connectionString, message => app.Logger.LogInformation("{Message}", message));
    try
    {
        await migrator.MigrateAsync(createDatabase: true);
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex,
            "Could not create or update the database. Check ConnectionStrings:CourtDiary in appsettings.Development.json " +
            "and that SQL Server is running.");
        throw;
    }

    if (migrateOnly)
        return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

// Security headers: only our own scripts may run, and the site cannot be shown inside another site.
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; " +
        "connect-src 'self'; media-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'self'; object-src 'none'";
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();

// Health check for the hosting server: "Healthy" when the database answers.
app.MapGet("/health", async (DatabaseMaintenance db, CancellationToken ct) =>
{
    try
    {
        return await db.PingAsync(ct) ? Results.Text("Healthy") : Results.StatusCode(503);
    }
    catch
    {
        return Results.StatusCode(503);
    }
}).AllowAnonymous();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program
{
}
