using System.Collections.Concurrent;
using System.Net;
using System.Net.Mail;
using System.Text.Json;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;
using CourtDiary.Core.Services;
using WebPush;

namespace CourtDiary.Web.Infrastructure;

/// <summary>
/// Development SMS sender: writes the code to the log and keeps it so the verify page can show it.
/// In production replace with a DLT-registered SMS provider implementing <see cref="ISmsSender"/>.
/// </summary>
public sealed class DevSmsSender(ILogger<DevSmsSender> log, IHostEnvironment env) : ISmsSender
{
    private static readonly ConcurrentDictionary<string, string> LastCodes = new();

    public Task SendOtpAsync(string mobile, string code, CancellationToken ct)
    {
        if (env.IsDevelopment())
        {
            LastCodes[mobile] = code;
            log.LogWarning("DEV SMS to {Mobile}: Court Diary code {Code}", PhoneRules.Mask(mobile), code);
        }
        else
        {
            log.LogError("No SMS provider configured; OTP for {Mobile} was not delivered.", PhoneRules.Mask(mobile));
        }
        return Task.CompletedTask;
    }

    public static string? Peek(string mobile) => LastCodes.TryGetValue(mobile, out var c) ? c : null;
}

public sealed class EmailOptions
{
    public string? From { get; set; } = "Court Diary <noreply@courtdiary.example>";
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUser { get; set; }
    public string? SmtpPassword { get; set; }
    public bool EnableSsl { get; set; } = true;

    /// <summary>Development: write each email as an .html file here instead of sending it.</summary>
    public string? PickupDirectory { get; set; }
}

public sealed class SmtpEmailSender(EmailOptions options, ILogger<SmtpEmailSender> log) : IEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.SmtpHost) || !string.IsNullOrWhiteSpace(options.PickupDirectory);

    public async Task SendAsync(string to, string subject, string html, string text, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(options.PickupDirectory))
        {
            Directory.CreateDirectory(options.PickupDirectory);
            var file = Path.Combine(options.PickupDirectory, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.html");
            await File.WriteAllTextAsync(file, $"<!-- To: {WebUtility.HtmlEncode(to)} | Subject: {WebUtility.HtmlEncode(subject)} -->\n{html}", ct);
            log.LogInformation("Email '{Subject}' written to {File}", subject, file);
            return;
        }
        using var msg = new MailMessage { From = new MailAddress(options.From!), Subject = subject, Body = text };
        msg.To.Add(to);
        msg.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, null, "text/html"));
        using var client = new SmtpClient(options.SmtpHost, options.SmtpPort) { EnableSsl = options.EnableSsl };
        if (!string.IsNullOrWhiteSpace(options.SmtpUser))
            client.Credentials = new NetworkCredential(options.SmtpUser, options.SmtpPassword);
        await client.SendMailAsync(msg, ct);
    }
}

public sealed class PushOptions
{
    public string Subject { get; set; } = "mailto:support@courtdiary.example";
    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }
}

public sealed class WebPushSender : IPushSender
{
    private readonly VapidDetails? _vapid;
    private readonly WebPushClient _client = new();
    private readonly ILogger<WebPushSender> _log;

    public WebPushSender(PushOptions options, IHostEnvironment env, ILogger<WebPushSender> log)
    {
        _log = log;
        var publicKey = options.PublicKey;
        var privateKey = options.PrivateKey;
        if ((string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey)) && env.IsDevelopment())
            (publicKey, privateKey) = DevKeys(env);
        if (!string.IsNullOrWhiteSpace(publicKey) && !string.IsNullOrWhiteSpace(privateKey))
            _vapid = new VapidDetails(options.Subject, publicKey, privateKey);
        else
            log.LogWarning("Web push is off: set Push:PublicKey and Push:PrivateKey (VAPID).");
    }

    public bool IsConfigured => _vapid is not null;
    public string? PublicKey => _vapid?.PublicKey;

    public async Task<PushResult> SendAsync(PushSubscriptionInfo s, PushMessage m, CancellationToken ct)
    {
        if (_vapid is null) return PushResult.Disabled;
        var payload = JsonSerializer.Serialize(new { title = m.Title, body = m.Body, url = m.Url, tag = m.Tag });
        try
        {
            await _client.SendNotificationAsync(new PushSubscription(s.Endpoint, s.P256dh, s.Auth), payload, _vapid, ct);
            return PushResult.Sent;
        }
        catch (WebPushException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return PushResult.Gone;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Push send failed");
            return PushResult.Failed;
        }
    }

    /// <summary>Development only: a VAPID key pair generated once and kept in App_Data.</summary>
    private static (string, string) DevKeys(IHostEnvironment env)
    {
        var file = Path.Combine(env.ContentRootPath, "App_Data", "vapid-dev.json");
        if (File.Exists(file))
        {
            var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))!;
            return (saved["publicKey"], saved["privateKey"]);
        }
        var keys = VapidHelper.GenerateVapidKeys();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["publicKey"] = keys.PublicKey, ["privateKey"] = keys.PrivateKey
        }));
        return (keys.PublicKey, keys.PrivateKey);
    }
}

/// <summary>In-process event that open pages show as a toast with sound (task reminders).</summary>
public sealed class ReminderHub : IReminderNotifier
{
    public event Action<DueReminder>? Reminded;
    public void Publish(DueReminder reminder) => Reminded?.Invoke(reminder);
}
