using System.ComponentModel.DataAnnotations;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Forms;

// Form models for EditForm. The stored procedures check the same rules again.

public sealed class CaseForm : IValidatableObject
{
    public Guid? CaseId { get; set; }

    [Required(ErrorMessage = "Choose a court.")]
    public Guid? CourtId { get; set; }

    [Required(ErrorMessage = "Enter the case number."), StringLength(50)]
    public string CaseNumber { get; set; } = "";

    [Range(1950, 2100, ErrorMessage = "Enter a year between 1950 and 2100.")]
    public short? CaseYear { get; set; }

    [RegularExpression("^[A-Za-z0-9]{16}$", ErrorMessage = "CNR must be 16 letters and digits.")]
    public string? Cnr { get; set; }

    [StringLength(50)] public string? CaseType { get; set; }
    [StringLength(100)] public string? JudgeName { get; set; }
    [StringLength(100)] public string? Stage { get; set; }
    public DateOnly? FilingDate { get; set; }

    // Only used for a new case: it adds the first hearing.
    public DateOnly? NextHearingDate { get; set; }

    public List<PartyForm> Parties { get; set; } = [];
    public byte[]? RowVersion { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (FilingDate is { } f && NextHearingDate is { } n && n < f)
            yield return new("The next date cannot be before the filing date.", [nameof(NextHearingDate)]);
        if (!Parties.Any(p => p.Role == PartyRole.Client && !p.IsBlank))
            yield return new("Add at least one client.", [nameof(Parties)]);
        foreach (var p in Parties.Where(p => !p.IsBlank))
            foreach (var r in p.Validate())
                yield return r;
    }

    public static CaseForm FromDetail(CaseDetail d)
    {
        var form = new CaseForm
        {
            CaseId = d.Case.CaseId,
            CourtId = d.Case.CourtId,
            CaseNumber = d.Case.CaseNumber,
            CaseYear = d.Case.CaseYear,
            Cnr = d.Case.Cnr,
            CaseType = d.Case.CaseType,
            JudgeName = d.Case.JudgeName,
            Stage = d.Case.Stage,
            FilingDate = d.Case.FilingDate,
            RowVersion = d.Case.RowVersion
        };
        foreach (var p in d.Parties)
        {
            form.Parties.Add(new PartyForm { PartyId = p.PartyId, Role = p.Role, Name = p.Name, Phone = p.Phone, Side = p.Side });
        }
        return form;
    }
}

public sealed class PartyForm
{
    public Guid? PartyId { get; set; }
    public PartyRole Role { get; set; } = PartyRole.Client;
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public PartySide? Side { get; set; }

    // An empty row in the form. It is ignored when saving.
    public bool IsBlank => string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Phone);

    public IEnumerable<ValidationResult> Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
            yield return new($"Enter a name for the {Role.Label().ToLowerInvariant()}.", [nameof(CaseForm.Parties)]);
        else if (Name.Length > 150)
            yield return new("Party names can be up to 150 characters.", [nameof(CaseForm.Parties)]);
        if (!string.IsNullOrWhiteSpace(Phone) && !PhoneRules.IsPhone(Phone))
            yield return new($"Check the phone number for {Name}.", [nameof(CaseForm.Parties)]);
    }
}

public sealed class RecordProceedingsForm : IValidatableObject
{
    public Guid HearingId { get; set; }
    public DateOnly HearingDate { get; set; }
    public byte[] RowVersion { get; set; } = [];

    [StringLength(2000, ErrorMessage = "Proceedings can be up to 2,000 characters.")]
    public string? Proceedings { get; set; }

    public HearingOutcome Outcome { get; set; } = HearingOutcome.Adjourned;
    public DateOnly? NextDate { get; set; }

    [StringLength(100)] public string? NextPurpose { get; set; }
    [StringLength(200)] public string? DisposalOutcome { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Outcome is not (HearingOutcome.Held or HearingOutcome.Adjourned or HearingOutcome.Disposed))
            yield return new("Choose an outcome.", [nameof(Outcome)]);
        if (Outcome != HearingOutcome.Disposed)
        {
            var error = DateRules.NextDateError(HearingDate, NextDate);
            if (error is not null) yield return new(error, [nameof(NextDate)]);
        }
    }

    public RecordProceedings ToCommand()
    {
        return new RecordProceedings
        {
            HearingId = HearingId,
            Proceedings = Proceedings?.Trim(),
            Outcome = Outcome,
            NextDate = Outcome == HearingOutcome.Disposed ? null : NextDate,
            NextPurpose = NextPurpose?.Trim(),
            DisposalOutcome = DisposalOutcome?.Trim(),
            RowVersion = RowVersion
        };
    }
}

public sealed class TaskForm
{
    public Guid? TaskId { get; set; }
    public Guid? CaseId { get; set; }

    [Required(ErrorMessage = "Enter a title."), StringLength(200)]
    public string Title { get; set; } = "";

    public TaskType TaskType { get; set; } = TaskType.Filing;

    [Required(ErrorMessage = "Choose a due date.")]
    public DateOnly? DueDate { get; set; }

    [Required(ErrorMessage = "Choose a due time.")]
    public TimeOnly? DueTime { get; set; } = new(10, 0);

    public byte[]? RowVersion { get; set; }

    public DateTimeOffset DueAt => IndiaTime.At(DueDate!.Value, DueTime!.Value);
}

public sealed class ProfileForm
{
    [StringLength(100)] public string? FullName { get; set; }
    [EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(256)] public string? Email { get; set; }
    [StringLength(50)] public string? EnrolmentNo { get; set; }
    [StringLength(300)] public string? PrimaryCourts { get; set; }
    [StringLength(400)] public string? ChamberAddress { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public static ProfileForm From(UserProfile p)
    {
        return new ProfileForm
        {
            FullName = p.FullName,
            Email = p.Email,
            EnrolmentNo = p.EnrolmentNo,
            PrimaryCourts = p.PrimaryCourts,
            ChamberAddress = p.ChamberAddress,
            RowVersion = p.RowVersion
        };
    }
}

public sealed class SettingsForm
{
    public TimeOnly DigestTime { get; set; } = new(8, 0);
    public bool EmailDigest { get; set; } = true;
    public bool PushDigest { get; set; } = true;
    public bool EveningDigest { get; set; }
    public TimeOnly EveningTime { get; set; } = new(19, 0);
    public string AlertSound { get; set; } = "chime";
    public byte[] RowVersion { get; set; } = [];

    public static readonly string[] Sounds = ["chime", "bell", "none"];

    public static SettingsForm From(UserProfile p)
    {
        return new SettingsForm
        {
            DigestTime = p.DigestTime,
            EmailDigest = p.EmailDigest,
            PushDigest = p.PushDigest,
            EveningDigest = p.EveningDigest,
            EveningTime = p.EveningTime,
            AlertSound = p.AlertSound,
            RowVersion = p.RowVersion
        };
    }
}

public sealed class CourtForm
{
    [Required(ErrorMessage = "Enter the court name."), StringLength(150)]
    public string Name { get; set; } = "";
    public CourtType CourtType { get; set; } = CourtType.District;
    [StringLength(100)] public string? District { get; set; }
    [StringLength(100)] public string? State { get; set; }
}

public sealed class DisposeForm
{
    [Required(ErrorMessage = "Enter the disposal date.")]
    public DateOnly? DisposalDate { get; set; }
    [StringLength(200)] public string? Outcome { get; set; }
}

public sealed class RescheduleForm
{
    [Required(ErrorMessage = "Choose the new date.")]
    public DateOnly? NewDate { get; set; }
    [StringLength(200)] public string? Reason { get; set; }
}

public sealed class BulkShiftForm : IValidatableObject
{
    [Required] public DateOnly? FromDate { get; set; }
    [Required(ErrorMessage = "Choose the new date.")] public DateOnly? ToDate { get; set; }
    [StringLength(200)] public string? Reason { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (FromDate is not null && ToDate == FromDate)
            yield return new("Choose a different date.", [nameof(ToDate)]);
    }
}
