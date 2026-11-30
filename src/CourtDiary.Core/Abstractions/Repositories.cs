using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Abstractions;

// Implemented in CourtDiary.Data with ADO.NET; every method calls exactly one stored procedure.

public interface IAuthRepository
{
    /// <returns>True when the number has no account yet (the verify page then asks for consent).</returns>
    Task<bool> CreateOtpAsync(string mobile, string code, CancellationToken ct);
    Task<SignedInUser> VerifyOtpAsync(string mobile, string code, string? consentVersion, CancellationToken ct);
}

public interface IUserRepository
{
    Task<UserProfile?> GetAsync(Guid userId, CancellationToken ct);
    Task UpdateProfileAsync(Guid userId, ProfileForm form, CancellationToken ct);
    Task UpdateSettingsAsync(Guid userId, SettingsForm form, CancellationToken ct);
    Task SignOutEverywhereAsync(Guid userId, CancellationToken ct);
    Task DeleteAsync(Guid userId, CancellationToken ct);
}

public interface ICourtRepository
{
    Task<IReadOnlyList<Court>> ListAsync(Guid? userId, bool systemOnly, CancellationToken ct);
    Task<Guid> CreateAsync(Guid? userId, bool isSystem, CourtForm form, CancellationToken ct);
    Task DeleteAsync(Guid? userId, bool isSystem, Guid courtId, CancellationToken ct);
}

public interface ICaseRepository
{
    Task<PagedResult<CaseListItem>> ListAsync(Guid userId, CaseQuery query, CancellationToken ct);
    Task<PagedResult<CaseListItem>> ListByCourtLevelAsync(Guid userId, CourtLevel level, CaseView view, string? search,
        int page, int pageSize, CancellationToken ct);
    Task<CaseDetail?> GetAsync(Guid userId, Guid caseId, CancellationToken ct);
    Task<Guid> SaveAsync(Guid userId, CaseForm form, CancellationToken ct);
    Task DisposeAsync(Guid userId, Guid caseId, DateOnly disposalDate, string? outcome, byte[] rowVersion, CancellationToken ct);
    Task ArchiveAsync(Guid userId, Guid caseId, bool archive, byte[] rowVersion, CancellationToken ct);
    Task UpdateNotesAsync(Guid userId, Guid caseId, string? notes, byte[] rowVersion, CancellationToken ct);
    Task DeleteAsync(Guid userId, Guid caseId, CancellationToken ct);
}

public interface IHearingRepository
{
    Task<IReadOnlyList<HearingListItem>> ListByDateAsync(Guid userId, DateOnly date, CancellationToken ct);
    Task<IReadOnlyList<HearingListItem>> ListPendingAsync(Guid userId, CancellationToken ct);
    Task RecordProceedingsAsync(Guid userId, RecordProceedings command, CancellationToken ct);
    Task RescheduleAsync(Guid userId, Guid hearingId, DateOnly newDate, string? reason, byte[] rowVersion, CancellationToken ct);
    Task<int> BulkShiftAsync(Guid userId, DateOnly fromDate, DateOnly toDate, string? reason, CancellationToken ct);
    Task ScheduleAsync(Guid userId, Guid caseId, DateOnly date, string? purpose, CancellationToken ct);
    Task<IReadOnlyList<CalendarDayCount>> MonthCountsAsync(Guid userId, DateOnly monthStart, CancellationToken ct);
}

public interface ITaskRepository
{
    Task<IReadOnlyList<TaskItem>> ListAsync(Guid userId, TaskView view, Guid? caseId, CancellationToken ct);
    Task<Guid> SaveAsync(Guid userId, TaskForm form, CancellationToken ct);
    Task CompleteAsync(Guid userId, Guid taskId, bool done, CancellationToken ct);
    Task DeleteAsync(Guid userId, Guid taskId, CancellationToken ct);
    Task<IReadOnlyList<DueReminder>> ClaimDueAsync(DateTimeOffset now, CancellationToken ct);
}

public interface INoteRepository
{
    Task<IReadOnlyList<NoteSummary>> ListAsync(Guid userId, CancellationToken ct);
    Task<Note?> GetAsync(Guid userId, Guid noteId, CancellationToken ct);
    Task<Guid> SaveAsync(Guid userId, Guid? noteId, string body, byte[]? rowVersion, CancellationToken ct);
    Task DeleteAsync(Guid userId, Guid noteId, CancellationToken ct);
}

public interface INotificationRepository
{
    Task<IReadOnlyList<DigestRecipient>> UsersDueAsync(NotificationKind kind, DateOnly forDate, TimeOnly from, TimeOnly to, CancellationToken ct);
    Task<DigestItems> ItemsForUserAsync(Guid userId, DateOnly forDate, CancellationToken ct);
    Task LogAsync(Guid userId, NotificationKind kind, DateOnly forDate, NotificationChannel channel,
        NotificationStatus status, string? detail, CancellationToken ct);
    Task UpsertPushAsync(Guid userId, PushSubscriptionInfo sub, CancellationToken ct);
    Task DeletePushAsync(string endpoint, Guid? userId, CancellationToken ct);
    Task<IReadOnlyList<PushSubscriptionInfo>> ListPushAsync(Guid userId, CancellationToken ct);
}

public interface IExportRepository
{
    /// <summary>Streams all of a user's cases and hearings as CSV straight from the data reader.</summary>
    Task WriteCasesCsvAsync(Guid userId, Stream output, CancellationToken ct);
}

public interface IAdminRepository
{
    Task<AdminStats> StatsAsync(CancellationToken ct);
    Task<IReadOnlyList<AdminUserRow>> LookupAsync(string term, CancellationToken ct);
    Task SetRoleAsync(Guid userId, UserRole role, CancellationToken ct);
}

public interface IMaintenanceRepository
{
    Task<int> PurgeAsync(int days, CancellationToken ct);
    Task<bool> PingAsync(CancellationToken ct);

    /// <summary>Runs <paramref name="work"/> only if this instance wins sp_getapplock on <paramref name="lockName"/>.</summary>
    Task<bool> RunExclusiveAsync(string lockName, Func<CancellationToken, Task> work, CancellationToken ct);
}

// Outbound channels, implemented in the web project.

public interface ISmsSender
{
    Task SendOtpAsync(string mobile, string code, CancellationToken ct);
}

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(string to, string subject, string html, string text, CancellationToken ct);
}

public interface IPushSender
{
    bool IsConfigured { get; }
    string? PublicKey { get; }
    Task<PushResult> SendAsync(PushSubscriptionInfo subscription, PushMessage message, CancellationToken ct);
}
