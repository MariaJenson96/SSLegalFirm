using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CourtDiary.Core.Services;

// Sends the daily list: today's list in the morning, and tomorrow's list in the evening for users who want it.
public class DigestService
{
    private readonly INotificationRepository _notifications;
    private readonly IEmailSender _email;
    private readonly PushService _push;
    private readonly IClock _clock;
    private readonly CourtDiaryOptions _options;
    private readonly ILogger<DigestService> _log;

    public DigestService(INotificationRepository notifications, IEmailSender email, PushService push, IClock clock,
        IOptions<CourtDiaryOptions> options, ILogger<DigestService> log)
    {
        _notifications = notifications;
        _email = email;
        _push = push;
        _clock = clock;
        _options = options.Value;
        _log = log;
    }

    public async Task<int> RunAsync(NotificationKind kind, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var today = IndiaTime.Today(now);
        var timeNow = IndiaTime.TimeOfDay(now);

        // Look back two hours so a restart does not skip anyone. The log table stops double sends.
        var from = timeNow.Hour >= 2 ? timeNow.AddHours(-2) : TimeOnly.MinValue;
        var listDate = kind == NotificationKind.EveningDigest ? today.AddDays(1) : today;

        var users = await _notifications.UsersDueAsync(kind, today, from, timeNow, ct);
        foreach (var user in users)
        {
            var channel = NotificationChannel.None;
            var status = NotificationStatus.NothingToSend;
            string? detail = null;

            try
            {
                var items = await _notifications.ItemsForUserAsync(user.UserId, listDate, ct);
                if (!items.IsEmpty)
                {
                    if (user.EmailDigest && !string.IsNullOrWhiteSpace(user.Email) && _email.IsConfigured)
                    {
                        var mail = DigestFormatter.Email(user.FullName, listDate, kind, items, _options.BaseUrl);
                        await _email.SendAsync(user.Email, mail.Subject, mail.Html, mail.Text, ct);
                        channel |= NotificationChannel.Email;
                    }

                    if (user.PushDigest)
                    {
                        var sent = await _push.SendToUserAsync(user.UserId, DigestFormatter.Push(listDate, kind, items), ct);
                        if (sent > 0)
                            channel |= NotificationChannel.Push;
                    }

                    if (channel == NotificationChannel.None)
                    {
                        status = NotificationStatus.Failed;
                        detail = "No email address or push subscription";
                    }
                    else
                    {
                        status = NotificationStatus.Sent;
                    }
                }
            }
            catch (Exception ex)
            {
                status = NotificationStatus.Failed;
                detail = ex.Message.Length > 400 ? ex.Message.Substring(0, 400) : ex.Message;
                _log.LogError(ex, "Daily list for user {UserId} failed", user.UserId);
            }

            // Logged against today (the day it ran), so each list goes out once a day.
            await _notifications.LogAsync(user.UserId, kind, today, channel, status, detail, ct);
        }

        return users.Count;
    }
}
