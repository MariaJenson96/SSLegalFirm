using System.Text;
using CourtDiary.Web.Forms;
using CourtDiary.Web.Models;
using CourtDiary.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CourtDiary.Tests;

// Runs the services against a real SQL Server database (see DatabaseFixture).
[Collection("db")]
public class ProcedureTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static DateOnly TodayIst => IndiaTime.Today(DateTimeOffset.UtcNow);

    private readonly DatabaseFixture _fx;

    public ProcedureTests(DatabaseFixture fx)
    {
        _fx = fx;
    }

    private async Task<Court> CourtAsync(CourtLevel level)
    {
        var courts = await new CourtService(_fx.Db).ListAsync(null, true, Ct);
        return courts.First(c => c.CourtLevel == level);
    }

    private async Task<Guid> NewCaseAsync(Guid userId, CourtLevel level, string number, DateOnly? next, string client = "R. Kumar")
    {
        var court = await CourtAsync(level);
        var form = new CaseForm
        {
            CourtId = court.CourtId,
            CaseNumber = number,
            CaseYear = 2026,
            Stage = "Admission",
            NextHearingDate = next,
            Parties =
            {
                new PartyForm { Role = PartyRole.Client, Name = client, Phone = "9000000001", Side = PartySide.Petitioner },
                new PartyForm { Role = PartyRole.OppositeParty, Name = "State of Tamil Nadu" }
            }
        };
        return await new CaseService(_fx.Db).SaveAsync(userId, form, Ct);
    }

    private static RecordProceedings Adjourn(HearingListItem h, string proceedings, DateOnly next, string? purpose)
    {
        return new RecordProceedings
        {
            HearingId = h.HearingId,
            Proceedings = proceedings,
            Outcome = HearingOutcome.Adjourned,
            NextDate = next,
            NextPurpose = purpose,
            RowVersion = h.RowVersion
        };
    }

    [Fact]
    public async Task Otp_wrong_code_then_lock_after_five_attempts()
    {
        DatabaseFixture.SkipIfNoServer();
        var auth = _fx.Auth();

        var request = await auth.RequestOtpAsync("9811111111", Ct);
        Assert.True(request.IsNewUser);
        var rightCode = _fx.Sms.LastCode;
        var wrongCode = rightCode == "000000" ? "111111" : "000000";

        var wrong = await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyAsync("9811111111", wrongCode, true, Ct));
        Assert.Equal(BusinessRuleException.OtpWrong, wrong.Number);

        for (int i = 0; i < 3; i++)
            await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyAsync("9811111111", wrongCode, true, Ct));

        var locked = await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyAsync("9811111111", wrongCode, true, Ct));
        Assert.Equal(BusinessRuleException.OtpLocked, locked.Number);

        // Even the right code is refused now, and no new code can be requested for 15 minutes.
        await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyAsync("9811111111", rightCode, true, Ct));
        var again = await Assert.ThrowsAsync<BusinessRuleException>(() => auth.RequestOtpAsync("9811111111", Ct));
        Assert.Equal(BusinessRuleException.OtpLocked, again.Number);
    }

    [Fact]
    public async Task New_user_needs_consent()
    {
        DatabaseFixture.SkipIfNoServer();
        var auth = _fx.Auth();

        await auth.RequestOtpAsync("9822222222", Ct);
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyAsync("9822222222", _fx.Sms.LastCode, false, Ct));
        Assert.Equal(BusinessRuleException.ConsentRequired, ex.Number);

        var user = await auth.VerifyAsync("9822222222", _fx.Sms.LastCode, true, Ct);
        Assert.Equal(UserRole.Advocate, user.Role);
    }

    [Fact]
    public async Task Case_save_with_parties_round_trips()
    {
        DatabaseFixture.SkipIfNoServer();
        var user = await _fx.NewUserAsync();
        var caseId = await NewCaseAsync(user.UserId, CourtLevel.HighCourt, "WP 100", TodayIst, "முருகன்");

        var detail = await new CaseService(_fx.Db).GetAsync(user.UserId, caseId, Ct);
        Assert.NotNull(detail);
        Assert.Equal("WP 100/2026", detail.Case.DisplayNumber);
        Assert.Equal(2, detail.Parties.Count);
        Assert.Equal("முருகன்", detail.ClientName);
        Assert.Single(detail.Hearings);   // the first scheduled hearing
        Assert.Equal(TodayIst, detail.NextScheduled!.HearingDate);
    }

    [Fact]
    public async Task One_advocate_can_never_see_or_change_another_advocates_data()
    {
        DatabaseFixture.SkipIfNoServer();
        var a = await _fx.NewUserAsync();
        var b = await _fx.NewUserAsync();
        var caseId = await NewCaseAsync(a.UserId, CourtLevel.HighCourt, "WP 200", TodayIst);
        var cases = new CaseService(_fx.Db);
        var hearings = new HearingService(_fx.Db);
        var notes = new NoteService(_fx.Db);

        // Guessing an id returns nothing.
        Assert.Null(await cases.GetAsync(b.UserId, caseId, Ct));
        Assert.Empty((await cases.ListAsync(b.UserId, new CaseQuery { Search = "WP 200" }, Ct)).Items);
        Assert.Empty(await hearings.ListByDateAsync(b.UserId, TodayIst, Ct));

        var h = (await hearings.ListByDateAsync(a.UserId, TodayIst, Ct)).Single();
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            hearings.RecordAsync(b.UserId, Adjourn(h, "x", TodayIst.AddDays(7), null), Ct));
        Assert.Equal(BusinessRuleException.HearingNotFound, ex.Number);

        var noteId = await notes.SaveAsync(a.UserId, null, "private", null, Ct);
        Assert.Null(await notes.GetAsync(b.UserId, noteId, Ct));
        Assert.Empty(await notes.ListAsync(b.UserId, Ct));
        await Assert.ThrowsAsync<BusinessRuleException>(() => notes.DeleteAsync(b.UserId, noteId, Ct));
    }

    [Fact]
    public async Task Record_proceedings_rules_and_concurrency()
    {
        DatabaseFixture.SkipIfNoServer();
        var user = await _fx.NewUserAsync();
        var caseId = await NewCaseAsync(user.UserId, CourtLevel.DistrictCourt, "OS 300", TodayIst);
        var hearings = new HearingService(_fx.Db);
        var h = (await hearings.ListByDateAsync(user.UserId, TodayIst, Ct)).Single();

        var tooEarly = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            hearings.RecordAsync(user.UserId, Adjourn(h, "x", TodayIst, null), Ct));
        Assert.Equal(BusinessRuleException.NextDateNotAfterHearing, tooEarly.Number);

        var next = TodayIst.AddDays(14);
        await hearings.RecordAsync(user.UserId, Adjourn(h, "Counter filed", next, "Arguments"), Ct);

        // Same RowVersion again: it was changed in another tab.
        await Assert.ThrowsAsync<ConcurrencyException>(() =>
            hearings.RecordAsync(user.UserId, Adjourn(h, "again", next, null), Ct));

        var detail = (await new CaseService(_fx.Db).GetAsync(user.UserId, caseId, Ct))!;
        Assert.Equal(next, detail.Case.NextHearingDate);
        Assert.Equal("Arguments", detail.Case.Stage);
        Assert.Equal(2, detail.Hearings.Count);
    }

    [Fact]
    public async Task Court_diary_views_show_only_their_court_level()
    {
        DatabaseFixture.SkipIfNoServer();
        var user = await _fx.NewUserAsync();
        await NewCaseAsync(user.UserId, CourtLevel.HighCourt, "WP 1", TodayIst.AddDays(3));
        await NewCaseAsync(user.UserId, CourtLevel.DistrictCourt, "OS 1", TodayIst.AddDays(3));
        await NewCaseAsync(user.UserId, CourtLevel.Other, "CC 1", TodayIst.AddDays(3));
        var cases = new CaseService(_fx.Db);

        var highCourt = await cases.ListByCourtLevelAsync(user.UserId, CourtLevel.HighCourt, CaseView.Upcoming, null, 1, Ct);
        var district = await cases.ListByCourtLevelAsync(user.UserId, CourtLevel.DistrictCourt, CaseView.Upcoming, null, 1, Ct);
        Assert.Equal(["WP 1"], highCourt.Items.Select(c => c.CaseNumber));
        Assert.Equal(["OS 1"], district.Items.Select(c => c.CaseNumber));

        // Tribunal and consumer cases ("Other") only show on the Cases page.
        Assert.Equal(3, (await cases.ListAsync(user.UserId, new CaseQuery(), Ct)).Total);
    }

    [Fact]
    public async Task Bulk_shift_moves_every_hearing_of_a_date()
    {
        DatabaseFixture.SkipIfNoServer();
        var user = await _fx.NewUserAsync();
        var day = TodayIst.AddDays(5);
        await NewCaseAsync(user.UserId, CourtLevel.HighCourt, "WP 7", day);
        await NewCaseAsync(user.UserId, CourtLevel.DistrictCourt, "OS 7", day);
        var hearings = new HearingService(_fx.Db);

        var moved = await hearings.BulkShiftAsync(user.UserId, new BulkShiftForm { FromDate = day, ToDate = day.AddDays(7), Reason = "Strike" }, Ct);
        Assert.Equal(2, moved);
        Assert.Empty(await hearings.ListByDateAsync(user.UserId, day, Ct));
        Assert.Equal(2, (await hearings.ListByDateAsync(user.UserId, day.AddDays(7), Ct)).Count);
    }

    [Fact]
    public async Task Csv_export_is_utf8_with_bom_and_escapes_formulas()
    {
        DatabaseFixture.SkipIfNoServer();
        var user = await _fx.NewUserAsync();
        await NewCaseAsync(user.UserId, CourtLevel.HighCourt, "WP 9", TodayIst, "=HYPERLINK(\"x\")");

        using var ms = new MemoryStream();
        await new ProfileService(_fx.Db).ExportCsvAsync(user.UserId, ms, Ct);
        var bytes = ms.ToArray();

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.StartsWith("CaseNumber,CaseYear,CNR", text);
        Assert.Contains("WP 9", text);
        Assert.DoesNotContain(",=HYPERLINK", text);
    }

    [Fact]
    public async Task Account_delete_erases_everything()
    {
        DatabaseFixture.SkipIfNoServer();
        var user = await _fx.NewUserAsync();
        await NewCaseAsync(user.UserId, CourtLevel.HighCourt, "WP 11", TodayIst);
        await new NoteService(_fx.Db).SaveAsync(user.UserId, null, "note", null, Ct);

        var profiles = new ProfileService(_fx.Db);
        await profiles.DeleteAccountAsync(user.UserId, Ct);

        Assert.Null(await profiles.GetAsync(user.UserId, Ct));
        Assert.Empty(await new NoteService(_fx.Db).ListAsync(user.UserId, Ct));
    }

    [Fact]
    public async Task Task_reminders_are_claimed_once()
    {
        DatabaseFixture.SkipIfNoServer();
        var user = await _fx.NewUserAsync();
        var tasks = new TaskService(_fx.Db);
        var now = DateTimeOffset.UtcNow;
        var dueIst = IndiaTime.ToIst(now.AddMinutes(-1));

        await tasks.SaveAsync(user.UserId, new TaskForm
        {
            Title = "File vakalat",
            TaskType = TaskType.Filing,
            DueDate = DateOnly.FromDateTime(dueIst.DateTime),
            DueTime = TimeOnly.FromDateTime(dueIst.DateTime)
        }, Ct);

        var first = await tasks.ClaimDueAsync(now.AddSeconds(5), Ct);
        Assert.Contains(first, r => r.UserId == user.UserId && r.Title == "File vakalat");

        var second = await tasks.ClaimDueAsync(now.AddSeconds(5), Ct);
        Assert.DoesNotContain(second, r => r.UserId == user.UserId);
    }

    [Fact]
    public async Task Daily_list_is_sent_once_at_the_users_time()
    {
        DatabaseFixture.SkipIfNoServer();
        var user = await _fx.NewUserAsync();
        var profiles = new ProfileService(_fx.Db);
        var profile = (await profiles.GetAsync(user.UserId, Ct))!;
        await profiles.UpdateProfileAsync(user.UserId, new ProfileForm { Email = "adv@example.com", RowVersion = profile.RowVersion }, Ct);
        await NewCaseAsync(user.UserId, CourtLevel.HighCourt, "WP 12", TodayIst);

        // 8:05 AM today in India: just after the default 8:00 digest time.
        var clock = new FixedClock(IndiaTime.At(TodayIst, new TimeOnly(8, 5)).ToUniversalTime());
        var email = new TestEmailSender();
        var push = new PushService(_fx.Db, new NoPush(), NullLogger<PushService>.Instance);
        var digest = new DigestService(_fx.Db, email, push, clock, Options.Create(new CourtDiaryOptions()), NullLogger<DigestService>.Instance);

        await digest.RunAsync(NotificationKind.MorningDigest, Ct);
        await digest.RunAsync(NotificationKind.MorningDigest, Ct);   // a second run in the same window sends nothing

        var mine = email.Sent.Where(m => m.To == "adv@example.com").ToList();
        Assert.Single(mine);
        Assert.Contains("WP 12/2026", mine[0].Html);
    }

    private class FixedClock : IClock
    {
        public FixedClock(DateTimeOffset now)
        {
            UtcNow = now;
        }

        public DateTimeOffset UtcNow { get; }
    }

    private class NoPush : IPushSender
    {
        public bool IsConfigured => false;
        public string? PublicKey => null;

        public Task<PushResult> SendAsync(PushSubscriptionInfo subscription, PushMessage message, CancellationToken ct)
        {
            return Task.FromResult(PushResult.Disabled);
        }
    }

    private class TestEmailSender : IEmailSender
    {
        public List<(string To, string Subject, string Html)> Sent { get; } = new();
        public bool IsConfigured => true;

        public Task SendAsync(string to, string subject, string html, string text, CancellationToken ct)
        {
            lock (Sent)
                Sent.Add((to, subject, html));
            return Task.CompletedTask;
        }
    }
}
