using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
using Microsoft.Extensions.Logging;

namespace CourtDiary.Core.Services;

public class PushService
{
    private readonly INotificationRepository _notifications;
    private readonly IPushSender _sender;
    private readonly ILogger<PushService> _log;

    public PushService(INotificationRepository notifications, IPushSender sender, ILogger<PushService> log)
    {
        _notifications = notifications;
        _sender = sender;
        _log = log;
    }

    public bool IsConfigured => _sender.IsConfigured;
    public string? PublicKey => _sender.PublicKey;

    // Sends to every browser the user has turned notifications on in. Returns how many it reached.
    public async Task<int> SendToUserAsync(Guid userId, PushMessage message, CancellationToken ct)
    {
        if (!_sender.IsConfigured)
            return 0;

        int sent = 0;
        var subscriptions = await _notifications.ListPushAsync(userId, ct);
        foreach (var sub in subscriptions)
        {
            var result = await _sender.SendAsync(sub, message, ct);
            if (result == PushResult.Sent)
            {
                sent++;
            }
            else if (result == PushResult.Gone)
            {
                // The browser has dropped this subscription, so remove it.
                await _notifications.DeletePushAsync(sub.Endpoint, null, ct);
                _log.LogInformation("Removed an old push subscription for user {UserId}", userId);
            }
        }
        return sent;
    }
}
