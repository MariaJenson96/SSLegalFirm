using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

public sealed class TaskService(ITaskRepository tasks)
{
    public Task<IReadOnlyList<TaskItem>> ListAsync(Guid userId, TaskView view, Guid? caseId, CancellationToken ct) =>
        tasks.ListAsync(userId, view, caseId, ct);

    public Task<Guid> SaveAsync(Guid userId, TaskForm form, CancellationToken ct)
    {
        form.Title = form.Title.Trim();
        return tasks.SaveAsync(userId, form, ct);
    }

    public Task CompleteAsync(Guid userId, Guid taskId, bool done, CancellationToken ct) => tasks.CompleteAsync(userId, taskId, done, ct);
    public Task DeleteAsync(Guid userId, Guid taskId, CancellationToken ct) => tasks.DeleteAsync(userId, taskId, ct);
}

public sealed class NoteService(INoteRepository notes)
{
    public const int MaxLength = 10_000;

    public Task<IReadOnlyList<NoteSummary>> ListAsync(Guid userId, CancellationToken ct) => notes.ListAsync(userId, ct);
    public Task<Note?> GetAsync(Guid userId, Guid noteId, CancellationToken ct) => notes.GetAsync(userId, noteId, ct);

    /// <summary>Saves the text exactly as typed (any language, line breaks kept).</summary>
    public Task<Guid> SaveAsync(Guid userId, Guid? noteId, string? body, byte[]? rowVersion, CancellationToken ct)
    {
        var error = Validate(body);
        if (error is not null) throw new BusinessRuleException(BusinessRuleException.NoteLength, error);
        return notes.SaveAsync(userId, noteId, body!, rowVersion, ct);
    }

    public Task DeleteAsync(Guid userId, Guid noteId, CancellationToken ct) => notes.DeleteAsync(userId, noteId, ct);

    public static string? Validate(string? body) =>
        string.IsNullOrWhiteSpace(body) ? "Type something before saving."
        : body.Length > MaxLength ? $"A note can be up to {MaxLength:N0} characters."
        : null;
}

public sealed class ProfileService(IUserRepository users, INotificationRepository notifications, IExportRepository export)
{
    public Task<UserProfile?> GetAsync(Guid userId, CancellationToken ct) => users.GetAsync(userId, ct);
    public Task UpdateProfileAsync(Guid userId, ProfileForm form, CancellationToken ct) => users.UpdateProfileAsync(userId, form, ct);
    public Task UpdateSettingsAsync(Guid userId, SettingsForm form, CancellationToken ct) => users.UpdateSettingsAsync(userId, form, ct);
    public Task SignOutEverywhereAsync(Guid userId, CancellationToken ct) => users.SignOutEverywhereAsync(userId, ct);
    public Task DeleteAccountAsync(Guid userId, CancellationToken ct) => users.DeleteAsync(userId, ct);

    public Task SavePushSubscriptionAsync(Guid userId, PushSubscriptionInfo sub, CancellationToken ct) =>
        notifications.UpsertPushAsync(userId, sub, ct);
    public Task RemovePushSubscriptionAsync(Guid userId, string endpoint, CancellationToken ct) =>
        notifications.DeletePushAsync(endpoint, userId, ct);
    public Task<IReadOnlyList<PushSubscriptionInfo>> ListPushSubscriptionsAsync(Guid userId, CancellationToken ct) =>
        notifications.ListPushAsync(userId, ct);

    public Task ExportCsvAsync(Guid userId, Stream output, CancellationToken ct) => export.WriteCasesCsvAsync(userId, output, ct);
}
