using System.Text;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;
using CourtDiary.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CourtDiary.Data.Tests;

[Collection("db")]
public class ProcedureTests(DatabaseFixture fx)
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static DateOnly TodayIst => IndiaTime.Today(DateTimeOffset.UtcNow);

    private async Task<Court> CourtAsync(CourtLevel level) =>
        (await new CourtRepository(fx.Db).ListAsync(null, true, Ct)).First(c => c.CourtLevel == level);

    private async Task<Guid> NewCaseAsync(Guid userId, CourtLevel level, string number, DateOnly? next, string client = "R. Kumar")
    {
        var court = await CourtAsync(level);
        return await new CaseRepository(fx.Db).SaveAsync(userId, new CaseForm
        {
            CourtId = court.CourtId, CaseNumber = number, CaseYear = 2026, Stage = "Admission", NextHearingDate = next,
            Parties = [new() { Role = PartyRole.Client, Name = client, Phone = "9000000001", Side = PartySide.Petitioner },
                       new() { Role = PartyRole.OppositeParty, Name = "State of Tamil Nadu" }]
        }, Ct);
    }

    [Fact]
    public async Task Otp_wrong_code_then_lock_after_five_attempts()
    {
        DatabaseFixture.SkipIfNoServer();
        var auth = new AuthRepository(fx.Db);
        Assert.True(await auth.CreateOtpAsync("9811111111", "654321", Ct));
        var wrong = await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyOtpAsync("9811111111", "000000", "v1", Ct));
        Assert.Equal(BusinessRuleException.OtpWrong, wrong.Number);
        for (var i = 0; i < 3; i++) await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyOtpAsync("9811111111", "000000", "v1", Ct));
        var locked = await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyOtpAsync("9811111111", "000000", "v1", Ct));
        Assert.Equal(BusinessRuleException.OtpLocked, locked.Number);
        // Even the right code is refused now, and new codes cannot be requested for 15 minutes.
        await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyOtpAsync("9811111111", "654321", "v1", Ct));
        var again = await Assert.ThrowsAsync<BusinessRuleException>(() => auth.CreateOtpAsync("9811111111", "111111", Ct));
        Assert.Equal(BusinessRuleException.OtpLocked, again.Number);
    }

    [Fact]
    public async Task New_user_needs_consent()
    {
        DatabaseFixture.SkipIfNoServer();
        var auth = new AuthRepository(fx.Db);
        await auth.CreateOtpAsync("9822222222", "222222", Ct);
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => auth.VerifyOtpAsync("9822222222", "222222", null, Ct));
        Assert.Equal(BusinessRuleException.ConsentRequired, ex.Number);
        var user = await auth.VerifyOtpAsync("9822222222", "222222", "v1", Ct);
        Assert.Equal(UserRole.Advocate, user.Role);
    }

    [Fact]
    public async Task Case_save_with_parties_tvp_round_trips()
    {
        DatabaseFixture.SkipIfNoServer();
        var u = await fx.NewUserAsync();
        var id = await NewCaseAsync(u.UserId, CourtLevel.HighCourt, "WP 100", TodayIst, "முருகன்");
        var d = await new CaseRepository(fx.Db).GetAsync(u.UserId, id, Ct);
        Assert.NotNull(d);
        Assert.Equal("WP 100/2026", d.Case.DisplayNumber);
        Assert.Equal(2, d.Parties.Count);
        Assert.Equal("முருகன்", d.ClientName);
        Assert.Single(d.Hearings);                       // the first scheduled hearing
        Assert.Equal(TodayIst, d.NextScheduled!.HearingDate);
    }

    [Fact]
    public async Task One_advocate_can_never_see_or_change_another_advocates_data()
    {
        DatabaseFixture.SkipIfNoServer();
        var a = await fx.NewUserAsync();
        var b = await fx.NewUserAsync();
        var caseId = await NewCaseAsync(a.UserId, CourtLevel.HighCourt, "WP 200", TodayIst);
        var cases = new CaseRepository(fx.Db);
        var hearings = new HearingRepository(fx.Db);
        var notes = new NoteRepository(fx.Db);

        Assert.Null(await cases.GetAsync(b.UserId, caseId, Ct));                          // guessing an ID returns nothing
        Assert.Empty((await cases.ListAsync(b.UserId, new CaseQuery { Search = "WP 200" }, Ct)).Items);
        Assert.Empty(await hearings.ListByDateAsync(b.UserId, TodayIst, Ct));

        var h = (await hearings.ListByDateAsync(a.UserId, TodayIst, Ct)).Single();
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => hearings.RecordProceedingsAsync(b.UserId,
            Adjourn(h, "x", TodayIst.AddDays(7), null), Ct));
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
        var u = await fx.NewUserAsync();
        var caseId = await NewCaseAsync(u.UserId, CourtLevel.DistrictCourt, "OS 300", TodayIst);
        var hearings = new HearingRepository(fx.Db);
        var h = (await hearings.ListByDateAsync(u.UserId, TodayIst, Ct)).Single();

        var tooEarly = await Assert.ThrowsAsync<BusinessRuleException>(() => hearings.RecordProceedingsAsync(u.UserId,
            Adjourn(h, "x", TodayIst, null), Ct));
        Assert.Equal(BusinessRuleException.NextDateNotAfterHearing, tooEarly.Number);

        var next = TodayIst.AddDays(14);
        await hearings.RecordProceedingsAsync(u.UserId,
            Adjourn(h, "Counter filed", next, "Arguments"), Ct);

        // Same RowVersion again: changed in another tab.
        await Assert.ThrowsAsync<ConcurrencyException>(() => hearings.RecordProceedingsAsync(u.UserId,
            Adjourn(h, "again", next, null), Ct));

        var d = (await new CaseRepository(fx.Db).GetAsync(u.UserId, caseId, Ct))!;
        Assert.Equal(next, d.Case.NextHearingDate);
        Assert.Equal("Arguments", d.Case.Stage);
        Assert.Equal(2, d.Hearings.Count);
    }

    [Fact]
    public async Task Court_diary_views_show_only_their_court_level()
    {
        DatabaseFixture.SkipIfNoServer();
        var u = await fx.NewUserAsync();
        await NewCaseAsync(u.UserId, CourtLevel.HighCourt, "WP 1", TodayIst.AddDays(3));
        await NewCaseAsync(u.UserId, CourtLevel.DistrictCourt, "OS 1", TodayIst.AddDays(3));
        await NewCaseAsync(u.UserId, CourtLevel.Other, "CC 1", TodayIst.AddDays(3));
        var cases = new CaseRepository(fx.Db);

        var hc = await cases.ListByCourtLevelAsync(u.UserId, CourtLevel.HighCourt, CaseView.Upcoming, null, 1, 50, Ct);
        var dc = await cases.ListByCourtLevelAsync(u.UserId, CourtLevel.DistrictCourt, CaseView.Upcoming, null, 1, 50, Ct);
        Assert.Equal(["WP 1"], hc.Items.Select(c => c.CaseNumber));
        Assert.Equal(["OS 1"], dc.Items.Select(c => c.CaseNumber));
        Assert.Equal(3, (await cases.ListAsync(u.UserId, new CaseQuery(), Ct)).Total);   // "Other" stays under Cases
    }

    [Fact]
    public async Task Bulk_shift_moves_every_hearing_of_a_date()
    {
        DatabaseFixture.SkipIfNoServer();
        var u = await fx.NewUserAsync();
        var day = TodayIst.AddDays(5);
        await NewCaseAsync(u.UserId, CourtLevel.HighCourt, "WP 7", day);
        await NewCaseAsync(u.UserId, CourtLevel.DistrictCourt, "OS 7", day);
        var hearings = new HearingRepository(fx.Db);
        Assert.Equal(2, await hearings.BulkShiftAsync(u.UserId, day, day.AddDays(7), "Strike", Ct));
        Assert.Empty(await hearings.ListByDateAsync(u.UserId, day, Ct));
        Assert.Equal(2, (await hearings.ListByDateAsync(u.UserId, day.AddDays(7), Ct)).Count);
    }

    [Fact]
    public async Task Csv_export_streams_utf8_with_bom()
    {
        DatabaseFixture.SkipIfNoServer();
        var u = await fx.NewUserAsync();
        await NewCaseAsync(u.UserId, CourtLevel.HighCourt, "WP 9", TodayIst, "=HYPERLINK(\"x\")");
        using var ms = new MemoryStream();
        await new ExportRepository(fx.Db).WriteCasesCsvAsync(u.UserId, ms, Ct);
        var bytes = ms.ToArray();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes[3..]);
        Assert.StartsWith("CaseNumber,CaseYear,CNR", text);
        Assert.Contains("WP 9", text);
        Assert.DoesNotContain(",=HYPERLINK", text);        // formula injection escaped
    }

    [Fact]
    public async Task Account_delete_erases_everything()
    {
        DatabaseFixture.SkipIfNoServer();
        var u = await fx.NewUserAsync();
        await NewCaseAsync(u.UserId, CourtLevel.HighCourt, "WP 11", TodayIst);
        await new NoteRepository(fx.Db).SaveAsync(u.UserId, null, "note", null, Ct);
        var users = new UserRepository(fx.Db);
        await users.DeleteAsync(u.UserId, Ct);
        Assert.Null(await users.GetAsync(u.UserId, Ct));
        Assert.Empty(await new NoteRepository(fx.Db).ListAsync(u.UserId, Ct));
    }

    [Fact]
    public async Task Task_reminders_are_claimed_once()
    {
        DatabaseFixture.SkipIfNoServer();
        var u = await fx.NewUserAsync();
        var tasks = new TaskRepository(fx.Db);
        var now = DateTimeOffset.UtcNow;
        await tasks.SaveAsync(u.UserId, new TaskForm
        {
            Title = "File vakalat", TaskType = TaskType.Filing,
            DueDate = DateOnly.FromDateTime(IndiaTime.ToIst(now.AddMinutes(-1)).DateTime),
            DueTime = TimeOnly.FromDateTime(IndiaTime.ToIst(now.AddMinutes(-1)).DateTime)
        }, Ct);
        var first = await tasks.ClaimDueAsync(now.AddSeconds(5), Ct);
        Assert.Contains(first, r => r.UserId == u.UserId && r.Title == "File vakalat");
        var second = await tasks.ClaimDueAsync(now.AddSeconds(5), Ct);
        Assert.DoesNotContain(second, r => r.UserId == u.UserId);
    }

    [Fact]
    public async Task Daily_digest_is_sent_once_at_the_users_time()
    {
        DatabaseFixture.SkipIfNoServer();
        var u = await fx.NewUserAsync();
        var users = new UserRepository(fx.Db);
        var profile = (await users.GetAsync(u.UserId, Ct))!;
        await users.UpdateProfileAsync(u.UserId, new ProfileForm { Email = "adv@example.com", RowVersion = profile.RowVersion }, Ct);
        var clock = new FixedClock(IndiaTime.At(TodayIst, new TimeOnly(8, 5)).ToUniversalTime());
        await NewCaseAsync(u.UserId, CourtLevel.HighCourt, "WP 12", TodayIst);

        var email = new CapturingEmail();
        var notifications = new NotificationRepository(fx.Db);
        var push = new PushService(notifications, new NoPush(), NullLogger<PushService>.Instance);
        var digest = new DigestService(notifications, email, push, clock, Options.Create(new CourtDiaryOptions()), NullLogger<DigestService>.Instance);

        await digest.RunAsync(NotificationKind.MorningDigest, Ct);
        await digest.RunAsync(NotificationKind.MorningDigest, Ct);    // second run in the same window
        var mine = email.Sent.Where(m => m.To == "adv@example.com").ToList();
        Assert.Single(mine);
        Assert.Contains("WP 12/2026", mine[0].Html);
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

    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }
    private sealed class NoPush : IPushSender
    {
        public bool IsConfigured => false;
        public string? PublicKey => null;
        public Task<PushResult> SendAsync(PushSubscriptionInfo s, PushMessage m, CancellationToken ct) => Task.FromResult(PushResult.Disabled);
    }
    private sealed class CapturingEmail : IEmailSender
    {
        public List<(string To, string Subject, string Html)> Sent { get; } = [];
        public bool IsConfigured => true;
        public Task SendAsync(string to, string subject, string html, string text, CancellationToken ct)
        {
            lock (Sent) Sent.Add((to, subject, html));
            return Task.CompletedTask;
        }
    }
}
