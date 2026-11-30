using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Models;
using Microsoft.Extensions.Options;

namespace CourtDiary.Web.Services;

// Sends the daily list: today's list in the morning, and tomorrow's list in the evening for users who want it.
public class DigestService
{
    private readonly SqlConnectionFactory _db;
    private readonly IEmailSender _email;
    private readonly PushService _push;
    private readonly IClock _clock;
    private readonly CourtDiaryOptions _options;
    private readonly ILogger<DigestService> _log;

    public DigestService(SqlConnectionFactory db, IEmailSender email, PushService push, IClock clock,
        IOptions<CourtDiaryOptions> options, ILogger<DigestService> log)
    {
        _db = db;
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

        var users = await GetUsersDueAsync(kind, today, from, timeNow, ct);
        foreach (var user in users)
        {
            var channel = NotificationChannel.None;
            var status = NotificationStatus.NothingToSend;
            string? detail = null;

            try
            {
                var items = await GetItemsAsync(user.UserId, listDate, ct);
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
            await NotificationLog.AddAsync(_db, user.UserId, kind, today, channel, status, detail, ct);
        }

        return users.Count;
    }

    // Users whose daily list time is between "from" and "to" and who have not had it today.
    private async Task<List<DigestRecipient>> GetUsersDueAsync(NotificationKind kind, DateOnly today, TimeOnly from, TimeOnly to, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Digest_UsersDue");
        cmd.Parameters.Add("@Kind", SqlDbType.TinyInt).Value = (byte)kind;
        cmd.Parameters.Add("@ForDate", SqlDbType.Date).Value = Db.Date(today);
        cmd.Parameters.Add("@FromTime", SqlDbType.Time).Value = from.ToTimeSpan();
        cmd.Parameters.Add("@ToTime", SqlDbType.Time).Value = to.ToTimeSpan();

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var users = new List<DigestRecipient>();
        while (await reader.ReadAsync(ct))
        {
            users.Add(new DigestRecipient
            {
                UserId = (Guid)reader["UserId"],
                FullName = reader["FullName"] as string,
                Email = reader["Email"] as string,
                EmailDigest = (bool)reader["EmailDigest"],
                PushDigest = (bool)reader["PushDigest"]
            });
        }
        return users;
    }

    // Two result sets: the day's hearings, then the day's open tasks.
    private async Task<DigestItems> GetItemsAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Digest_ItemsForUser");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@ForDate", SqlDbType.Date).Value = Db.Date(date);

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var items = new DigestItems();
        items.Hearings = await HearingService.ReadHearingsAsync(reader, ct);
        await reader.NextResultAsync(ct);
        items.Tasks = await TaskService.ReadTasksAsync(reader, ct);
        return items;
    }
}
