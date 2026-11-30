using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

public class ProfileService
{
    private readonly IUserRepository _users;
    private readonly INotificationRepository _notifications;
    private readonly IExportRepository _export;

    public ProfileService(IUserRepository users, INotificationRepository notifications, IExportRepository export)
    {
        _users = users;
        _notifications = notifications;
        _export = export;
    }

    public Task<UserProfile?> GetAsync(Guid userId, CancellationToken ct) => _users.GetAsync(userId, ct);

    public Task UpdateProfileAsync(Guid userId, ProfileForm form, CancellationToken ct) => _users.UpdateProfileAsync(userId, form, ct);

    public Task UpdateSettingsAsync(Guid userId, SettingsForm form, CancellationToken ct) => _users.UpdateSettingsAsync(userId, form, ct);

    public Task SignOutEverywhereAsync(Guid userId, CancellationToken ct) => _users.SignOutEverywhereAsync(userId, ct);

    public Task DeleteAccountAsync(Guid userId, CancellationToken ct) => _users.DeleteAsync(userId, ct);

    public Task SavePushSubscriptionAsync(Guid userId, PushSubscriptionInfo subscription, CancellationToken ct)
    {
        return _notifications.UpsertPushAsync(userId, subscription, ct);
    }

    public Task RemovePushSubscriptionAsync(Guid userId, string endpoint, CancellationToken ct)
    {
        return _notifications.DeletePushAsync(endpoint, userId, ct);
    }

    public Task<List<PushSubscriptionInfo>> ListPushSubscriptionsAsync(Guid userId, CancellationToken ct)
    {
        return _notifications.ListPushAsync(userId, ct);
    }

    public Task ExportCsvAsync(Guid userId, Stream output, CancellationToken ct)
    {
        return _export.WriteCasesCsvAsync(userId, output, ct);
    }
}
