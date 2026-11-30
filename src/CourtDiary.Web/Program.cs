using System.Threading.RateLimiting;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
using CourtDiary.Core.Services;
using CourtDiary.Data;
using CourtDiary.Web.BackgroundJobs;
using CourtDiary.Web.Components;
using CourtDiary.Web.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var appData = Path.Combine(builder.Environment.ContentRootPath, "App_Data");

// ---- UI: Blazor Web App, Interactive Server render mode (no Web API, no EF Core).
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(o => o.DetailedErrors = builder.Environment.IsDevelopment());

// ---- Authentication: mobile number + OTP, then an auth cookie. Own Users table, no ASP.NET Core Identity.
builder.Services.AddScoped<StampValidatingCookieEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "cd_auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        o.ExpireTimeSpan = TimeSpan.FromDays(30);
        o.SlidingExpiration = true;
        o.LoginPath = "/signin";
        o.LogoutPath = "/signout";
        o.AccessDeniedPath = "/";
        o.ReturnUrlParameter = "returnUrl";
        o.EventsType = typeof(StampValidatingCookieEvents);
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(CdClaims.AdminPolicy, p => p.RequireRole(CdClaims.AdminRole));
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, RevalidatingAuthStateProvider>();

// Cookies stay valid across restarts and instances. In Azure, persist to Blob Storage and protect with Key Vault
// (Azure.Extensions.AspNetCore.DataProtection.Blobs / .Keys); locally, a folder.
builder.Services.AddDataProtection()
    .SetApplicationName("CourtDiary")
    .PersistKeysToFileSystem(new DirectoryInfo(config["DataProtection:KeysPath"] ?? Path.Combine(appData, "keys")));

// ---- Abuse protection: sign-in posts are rate limited per IP (OTP per number is limited in the database).
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        HttpMethods.IsPost(ctx.Request.Method) && ctx.Request.Path.StartsWithSegments("/signin")
            ? RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 })
            : RateLimitPartition.GetNoLimiter("none"));
});

// ---- Data (ADO.NET + stored procedures) and Core services.
builder.Services.AddCourtDiaryData();
builder.Services.Configure<CourtDiaryOptions>(config.GetSection(CourtDiaryOptions.Section));
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CaseService>();
builder.Services.AddScoped<HearingService>();
builder.Services.AddScoped<CalendarService>();
builder.Services.AddScoped<TaskService>();
builder.Services.AddScoped<NoteService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<PushService>();
builder.Services.AddScoped<DigestService>();
builder.Services.AddScoped<ReminderService>();

// ---- Outbound channels.
builder.Services.AddSingleton(config.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions());
builder.Services.AddSingleton(config.GetSection("Push").Get<PushOptions>() ?? new PushOptions());
builder.Services.AddSingleton<ISmsSender, DevSmsSender>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<IPushSender, WebPushSender>();
builder.Services.AddSingleton<ReminderHub>();
builder.Services.AddSingleton<IReminderNotifier>(sp => sp.GetRequiredService<ReminderHub>());

// ---- Per-connection UI state.
builder.Services.AddScoped<ToastService>();
builder.Services.AddScoped<NotesState>();

// ---- Background jobs.
var jobs = config.GetSection("Jobs").Get<JobOptions>() ?? new JobOptions();
builder.Services.AddSingleton(jobs);
if (jobs.Enabled)
{
    builder.Services.AddHostedService<DigestJob>();
    builder.Services.AddHostedService<TaskReminderJob>();
    builder.Services.AddHostedService<PurgeJob>();
}

builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
if (!string.IsNullOrWhiteSpace(config["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
    builder.Services.AddApplicationInsightsTelemetry();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/health").AllowAnonymous();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
