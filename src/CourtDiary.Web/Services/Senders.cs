using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

// SMS, email and push senders. The classes are in the Infrastructure folder.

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
