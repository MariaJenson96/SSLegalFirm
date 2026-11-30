using System.Net;
using System.Text;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CourtDiary.Core.Services;

public sealed class PushService(INotificationRepository notifications, IPushSender sender, ILogger<PushService> log)
{
    public bool IsConfigured => sender.IsConfigured;
    public string? PublicKey => sender.PublicKey;

    /// <returns>Number of browsers the message reached.</returns>
    public async Task<int> SendToUserAsync(Guid userId, PushMessage message, CancellationToken ct)
    {
        if (!sender.IsConfigured) return 0;
        var sent = 0;
        foreach (var sub in await notifications.ListPushAsync(userId, ct))
        {
            var result = await sender.SendAsync(sub, message, ct);
            if (result == PushResult.Sent) sent++;
            else if (result == PushResult.Gone)
            {
                // 404/410 from the push service: the browser dropped this subscription.
                await notifications.DeletePushAsync(sub.Endpoint, null, ct);
                log.LogInformation("Removed dead push subscription for user {UserId}", userId);
            }
        }
        return sent;
    }
}

/// <summary>Shows reminders as toasts in any open tab of the user (implemented by the web app).</summary>
public interface IReminderNotifier
{
    void Publish(DueReminder reminder);
}

public sealed class ReminderService(ITaskRepository tasks, INotificationRepository notifications, PushService push,
    IReminderNotifier inApp, IClock clock, ILogger<ReminderService> log)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var due = await tasks.ClaimDueAsync(clock.UtcNow, ct);
        foreach (var r in due)
        {
            inApp.Publish(r);
            var when = IndiaTime.ToIst(r.DueAt).ToString("h:mm tt");
            var body = r.CaseNumber is null ? $"{r.TaskType.Label()} · due {when}" : $"{r.CaseNumber} · {r.TaskType.Label()} · due {when}";
            var sent = 0;
            try { sent = await push.SendToUserAsync(r.UserId, new PushMessage(r.Title, body, "/tasks", $"task-{r.TaskId}"), ct); }
            catch (Exception ex) { log.LogWarning(ex, "Push for task {TaskId} failed", r.TaskId); }
            await notifications.LogAsync(r.UserId, NotificationKind.TaskReminder, IndiaTime.Today(r.DueAt),
                sent > 0 ? NotificationChannel.Push : NotificationChannel.None,
                NotificationStatus.Sent, sent > 0 ? null : "In-app only", ct);
        }
        return due.Count;
    }
}

public sealed class DigestService(INotificationRepository notifications, IEmailSender email, PushService push,
    IClock clock, IOptions<CourtDiaryOptions> options, ILogger<DigestService> log)
{
    /// <summary>Sends the morning list (today) or the evening list (tomorrow) to every user whose time has come.</summary>
    public async Task<int> RunAsync(NotificationKind kind, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = IndiaTime.Today(now);
        var nowTime = IndiaTime.TimeOfDay(now);
        // Catch up for up to two hours (restarts, slot swaps); NotificationLog stops repeats.
        var from = nowTime.Hour >= 2 ? nowTime.AddHours(-2) : TimeOnly.MinValue;
        var forDate = kind == NotificationKind.EveningDigest ? today.AddDays(1) : today;

        var users = await notifications.UsersDueAsync(kind, today, from, nowTime, ct);
        foreach (var u in users)
        {
            var channel = NotificationChannel.None;
            var status = NotificationStatus.NothingToSend;
            string? detail = null;
            try
            {
                var items = await notifications.ItemsForUserAsync(u.UserId, forDate, ct);
                if (!items.IsEmpty)
                {
                    if (u.EmailDigest && !string.IsNullOrWhiteSpace(u.Email) && email.IsConfigured)
                    {
                        var mail = DigestFormatter.Email(u.FullName, forDate, kind, items, options.Value.BaseUrl);
                        await email.SendAsync(u.Email!, mail.Subject, mail.Html, mail.Text, ct);
                        channel |= NotificationChannel.Email;
                    }
                    if (u.PushDigest && await push.SendToUserAsync(u.UserId, DigestFormatter.Push(forDate, kind, items), ct) > 0)
                        channel |= NotificationChannel.Push;
                    status = channel == NotificationChannel.None ? NotificationStatus.Failed : NotificationStatus.Sent;
                    if (channel == NotificationChannel.None) detail = "No email address or push subscription";
                }
            }
            catch (Exception ex)
            {
                status = NotificationStatus.Failed;
                detail = ex.Message.Length > 400 ? ex.Message[..400] : ex.Message;
                log.LogError(ex, "Digest for user {UserId} failed", u.UserId);
            }
            // The log row is written to "today", the day the digest ran, so it is sent once per day.
            await notifications.LogAsync(u.UserId, kind, today, channel, status, detail, ct);
        }
        return users.Count;
    }
}

public sealed record EmailContent(string Subject, string Html, string Text);

/// <summary>Builds the themed daily list: black header, gold date bar, hearings grouped by court.</summary>
public static class DigestFormatter
{
    public static EmailContent Email(string? name, DateOnly date, NotificationKind kind, DigestItems items, string baseUrl)
    {
        var heading = kind == NotificationKind.EveningDigest ? "Tomorrow's list" : "Today's list";
        var subject = $"{heading}: {Count(items.Hearings.Count, "hearing")}, {date:ddd dd MMM yyyy}";
        var groups = HearingService.GroupByCourt(items.Hearings);
        static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

        var html = new StringBuilder();
        html.Append("""<div style="font-family:Inter,Segoe UI,Arial,sans-serif;max-width:640px;margin:0 auto;color:#010101;background:#ffffff">""");
        html.Append("""<div style="background:#010101;color:#ffffff;padding:20px 24px;font-family:Georgia,serif;font-size:22px;font-weight:600">Court <span style="color:#C6A054">Diary</span></div>""");
        html.Append($"""<div style="background:#C6A054;color:#010101;padding:10px 24px;font-weight:600">{E(heading)} · {date:dddd, dd MMMM yyyy}</div>""");
        html.Append("""<div style="padding:20px 24px">""");
        html.Append($"<p>Good {(kind == NotificationKind.EveningDigest ? "evening" : "morning")}{(string.IsNullOrWhiteSpace(name) ? "" : ", " + E(name))}.</p>");
        foreach (var g in groups)
        {
            html.Append($"""<h3 style="font-size:16px;margin:20px 0 8px;border-bottom:1px solid #E6E6E6;padding-bottom:4px">{E(g.CourtName)} ({g.Items.Count})</h3>""");
            html.Append("""<table style="width:100%;border-collapse:collapse;font-size:14px">""");
            foreach (var h in g.Items)
                html.Append($"""<tr><td style="padding:6px 8px 6px 0;font-weight:600;white-space:nowrap;vertical-align:top">{E(h.DisplayNumber)}</td><td style="padding:6px 0;vertical-align:top">{E(h.Parties)}<br><span style="color:#5C5C5C">{E(h.Purpose ?? h.Stage)}</span></td></tr>""");
            html.Append("</table>");
        }
        if (items.Tasks.Count > 0)
        {
            html.Append("""<h3 style="font-size:16px;margin:20px 0 8px;border-bottom:1px solid #E6E6E6;padding-bottom:4px">Tasks</h3><ul style="padding-left:18px;font-size:14px">""");
            foreach (var t in items.Tasks)
                html.Append($"<li>{IndiaTime.ToIst(t.DueAt):h:mm tt} · {E(t.Title)}{(t.CaseNumber is null ? "" : " · " + E(t.CaseNumber))}</li>");
            html.Append("</ul>");
        }
        html.Append($"""<p style="margin-top:24px"><a href="{E(baseUrl)}/" style="background:#C6A054;color:#010101;padding:10px 18px;border-radius:8px;text-decoration:none;font-weight:600">Open Court Diary</a></p>""");
        html.Append("""<p style="color:#5C5C5C;font-size:12px;margin-top:24px">You get this email because the daily list is on in your Court Diary profile. Change the time or turn it off under Profile.</p>""");
        html.Append("</div></div>");

        var text = new StringBuilder($"{heading} · {date:dddd, dd MMMM yyyy}\n");
        foreach (var g in groups)
        {
            text.Append($"\n{g.CourtName} ({g.Items.Count})\n");
            foreach (var h in g.Items) text.Append($"  {h.DisplayNumber}  {h.Parties}  {h.Purpose ?? h.Stage}\n");
        }
        if (items.Tasks.Count > 0)
        {
            text.Append("\nTasks\n");
            foreach (var t in items.Tasks) text.Append($"  {IndiaTime.ToIst(t.DueAt):h:mm tt}  {t.Title}\n");
        }
        text.Append($"\n{baseUrl}/\n");
        return new EmailContent(subject, html.ToString(), text.ToString());
    }

    public static PushMessage Push(DateOnly date, NotificationKind kind, DigestItems items)
    {
        var heading = kind == NotificationKind.EveningDigest ? "Tomorrow" : "Today";
        var title = $"{heading}: {Count(items.Hearings.Count, "hearing")}" + (items.Tasks.Count > 0 ? $", {Count(items.Tasks.Count, "task")}" : "");
        var body = items.Hearings.Count == 0
            ? string.Join(" · ", items.Tasks.Take(3).Select(t => t.Title))
            : string.Join(" · ", HearingService.GroupByCourt(items.Hearings).Select(g => $"{g.CourtName}: {g.Items.Count}"));
        var url = kind == NotificationKind.EveningDigest ? $"/calendar?day={date:yyyy-MM-dd}" : "/";
        return new PushMessage(title, body, url, $"digest-{date:yyyyMMdd}-{(byte)kind}");
    }

    private static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";
}
