using System.ComponentModel.DataAnnotations;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;
using CourtDiary.Core.Services;

namespace CourtDiary.Core.Tests;

public class DateRulesTests
{
    private static readonly DateOnly Hearing = new(2027, 1, 18);

    [Fact] public void Next_date_after_hearing_is_ok() => Assert.Null(DateRules.NextDateError(Hearing, Hearing.AddDays(14)));
    [Fact] public void Next_date_on_hearing_day_is_rejected() =>
        Assert.Equal("Next date must be after the hearing date.", DateRules.NextDateError(Hearing, Hearing));
    [Fact] public void Missing_next_date_is_rejected() => Assert.NotNull(DateRules.NextDateError(Hearing, null));
    [Fact] public void Sunday_gives_a_warning() => Assert.Contains("Sunday", DateRules.SundayWarning(new DateOnly(2027, 1, 17)));
    [Fact] public void Weekday_gives_no_warning() => Assert.Null(DateRules.SundayWarning(new DateOnly(2027, 1, 18)));
}

public class PhoneRulesTests
{
    [Theory]
    [InlineData("9876543210", "9876543210")]
    [InlineData("+91 98765 43210", "9876543210")]
    [InlineData("09876543210", "9876543210")]
    [InlineData("919876543210", "9876543210")]
    [InlineData("1234567890", null)]   // Indian mobiles start with 6-9
    [InlineData("98765", null)]
    [InlineData(null, null)]
    public void Normalises_indian_mobiles(string? input, string? expected) => Assert.Equal(expected, PhoneRules.NormaliseMobile(input));

    [Fact] public void Masks_all_but_last_four() => Assert.Equal("******3210", PhoneRules.Mask("9876543210"));
}

public class IndiaTimeTests
{
    [Fact]
    public void Local_time_has_ist_offset() =>
        Assert.Equal(TimeSpan.FromHours(5.5), IndiaTime.At(new DateOnly(2027, 1, 18), new TimeOnly(8, 0)).Offset);

    [Fact]
    public void Today_rolls_over_at_ist_midnight()
    {
        var utc = new DateTimeOffset(2026, 11, 30, 18, 45, 0, TimeSpan.Zero);   // 00:15 IST on 1 Dec
        Assert.Equal(new DateOnly(2026, 12, 1), IndiaTime.Today(utc));
    }
}

public class FormValidationTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        if (model is IValidatableObject v && results.Count == 0) results.AddRange(v.Validate(new ValidationContext(model)));
        return results;
    }

    private static CaseForm ValidCase() => new()
    {
        CourtId = Guid.NewGuid(), CaseNumber = "WP 1", CaseYear = 2026,
        Parties = [new() { Role = PartyRole.Client, Name = "R. Kumar" }, new() { Role = PartyRole.OppositeParty }]
    };

    [Fact] public void Blank_party_rows_are_ignored() => Assert.Empty(Validate(ValidCase()));

    [Fact]
    public void A_client_is_required()
    {
        var f = ValidCase();
        f.Parties = [new() { Role = PartyRole.OppositeParty, Name = "State" }];
        Assert.Contains(Validate(f), r => r.ErrorMessage == "Add at least one client.");
    }

    [Theory]
    [InlineData("TNHC010012342026", true)]
    [InlineData("TNHC01001234202", false)]
    [InlineData("TNHC01001234202!", false)]
    public void Cnr_is_16_letters_and_digits(string cnr, bool ok)
    {
        var f = ValidCase();
        f.Cnr = cnr;
        Assert.Equal(ok, Validate(f).Count == 0);
    }

    [Fact]
    public void Record_proceedings_needs_a_later_next_date_unless_disposed()
    {
        var f = new RecordProceedingsForm { HearingDate = new DateOnly(2027, 1, 18), Outcome = HearingOutcome.Adjourned, NextDate = new DateOnly(2027, 1, 18) };
        Assert.Contains(Validate(f), r => r.MemberNames.Contains(nameof(RecordProceedingsForm.NextDate)));
        f.Outcome = HearingOutcome.Disposed;
        Assert.Empty(Validate(f));
        Assert.Null(f.ToCommand().NextDate);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("   \n ", false)]
    [InlineData("வணக்கம்\nline two", true)]
    public void Note_text_rules(string body, bool ok) => Assert.Equal(ok, NoteService.Validate(body) is null);

    [Fact] public void Note_over_10000_characters_is_rejected() => Assert.NotNull(NoteService.Validate(new string('a', 10_001)));
}

public class CalendarTests
{
    [Fact]
    public void December_2026_starts_on_tuesday_in_a_monday_first_grid()
    {
        var cells = CalendarService.BuildMonth(new DateOnly(2026, 12, 1),
            new List<CalendarDayCount> { new CalendarDayCount { Date = new DateOnly(2026, 12, 15), HearingCount = 3, OpenCount = 2 } }, today: new DateOnly(2026, 12, 1));
        Assert.Equal(35, cells.Count);
        Assert.Equal(new DateOnly(2026, 11, 30), cells[0].Date);
        Assert.False(cells[0].InMonth);
        Assert.True(cells[1].IsToday);
        Assert.Equal(3, cells.Single(c => c.Date.Day == 15 && c.InMonth).HearingCount);
        Assert.All(cells.Where(c => c.Date.DayOfWeek == DayOfWeek.Sunday), c => Assert.True(c.IsSunday));
    }
}

public class DigestFormatterTests
{
    private static HearingListItem H(string court, string no, string client)
    {
        return new HearingListItem
        {
            HearingDate = new DateOnly(2027, 1, 18),
            CaseNumber = no,
            CaseYear = 2026,
            CourtName = court,
            ClientName = client,
            OppositeParty = "State",
            Stage = "Arguments"
        };
    }

    [Fact]
    public void Email_groups_by_court_and_encodes_html()
    {
        var items = new DigestItems
        {
            Hearings = { H("Madras High Court", "WP 1", "<script>x</script>"), H("Family Court", "OP 2", "Lakshmi"), H("Madras High Court", "WP 3", "Ravi") }
        };
        var mail = DigestFormatter.Email("Adv. Priya", new DateOnly(2027, 1, 18), NotificationKind.MorningDigest, items, "https://app");
        Assert.Equal("Today's list: 3 hearings, Mon 18 Jan 2027", mail.Subject);
        Assert.Contains("Madras High Court (2)", mail.Html);
        Assert.Contains("Family Court (1)", mail.Html);
        Assert.DoesNotContain("<script>", mail.Html);
        Assert.Contains("&lt;script&gt;", mail.Html);
        Assert.Contains("#C6A054", mail.Html);   // gold date bar
    }

    [Fact]
    public void Push_summarises_counts_per_court()
    {
        var items = new DigestItems { Hearings = { H("Madras High Court", "WP 1", "A"), H("Family Court", "OP 2", "B") } };
        var push = DigestFormatter.Push(new DateOnly(2027, 1, 18), NotificationKind.EveningDigest, items);
        Assert.Equal("Tomorrow: 2 hearings", push.Title);
        Assert.Equal("Family Court: 1 · Madras High Court: 1", push.Body);
    }
}
