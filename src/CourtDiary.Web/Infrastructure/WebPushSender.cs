using System.Net;
using System.Text.Json;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
using WebPush;

namespace CourtDiary.Web.Infrastructure;

public class PushOptions
{
    public string Subject { get; set; } = "mailto:support@courtdiary.example";
    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }
}

public class WebPushSender : IPushSender
{
    private readonly WebPushClient _client = new WebPushClient();
    private readonly VapidDetails? _vapid;
    private readonly ILogger<WebPushSender> _log;

    public WebPushSender(PushOptions options, IHostEnvironment env, ILogger<WebPushSender> log)
    {
        _log = log;

        var publicKey = options.PublicKey;
        var privateKey = options.PrivateKey;

        // In development, make a key pair once and keep it in App_Data.
        if ((string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey)) && env.IsDevelopment())
        {
            var keys = LoadOrCreateDevKeys(env);
            publicKey = keys.PublicKey;
            privateKey = keys.PrivateKey;
        }

        if (!string.IsNullOrWhiteSpace(publicKey) && !string.IsNullOrWhiteSpace(privateKey))
            _vapid = new VapidDetails(options.Subject, publicKey, privateKey);
        else
            log.LogWarning("Web push is off. Set Push:PublicKey and Push:PrivateKey.");
    }

    public bool IsConfigured => _vapid != null;
    public string? PublicKey => _vapid?.PublicKey;

    public async Task<PushResult> SendAsync(PushSubscriptionInfo sub, PushMessage message, CancellationToken ct)
    {
        if (_vapid == null)
            return PushResult.Disabled;

        var payload = JsonSerializer.Serialize(new { title = message.Title, body = message.Body, url = message.Url, tag = message.Tag });
        try
        {
            await _client.SendNotificationAsync(new PushSubscription(sub.Endpoint, sub.P256dh, sub.Auth), payload, _vapid, ct);
            return PushResult.Sent;
        }
        catch (WebPushException ex) when (ex.StatusCode == HttpStatusCode.NotFound || ex.StatusCode == HttpStatusCode.Gone)
        {
            return PushResult.Gone;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.LogWarning(ex, "Push send failed");
            return PushResult.Failed;
        }
    }

    private static VapidDetails LoadOrCreateDevKeys(IHostEnvironment env)
    {
        var file = Path.Combine(env.ContentRootPath, "App_Data", "vapid-dev.json");
        if (File.Exists(file))
        {
            var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))!;
            return new VapidDetails { PublicKey = saved["publicKey"], PrivateKey = saved["privateKey"] };
        }

        var keys = VapidHelper.GenerateVapidKeys();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["publicKey"] = keys.PublicKey,
            ["privateKey"] = keys.PrivateKey
        });
        File.WriteAllText(file, json);
        return keys;
    }
}
