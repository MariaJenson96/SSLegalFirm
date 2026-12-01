using System.Net;
using System.Net.Mail;

namespace CourtDiary.Web.Infrastructure;

public class EmailOptions
{
    public string? From { get; set; } = "Court Diary <noreply@courtdiary.example>";
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUser { get; set; }
    public string? SmtpPassword { get; set; }
    public bool EnableSsl { get; set; } = true;

    // For development: save each email as an .html file in this folder instead of sending it.
    public string? PickupDirectory { get; set; }
}

// Sends the daily list email by SMTP (or saves it as a file in Development).
public class EmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<EmailSender> _log;

    public EmailSender(EmailOptions options, ILogger<EmailSender> log)
    {
        _options = options;
        _log = log;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.SmtpHost) || !string.IsNullOrWhiteSpace(_options.PickupDirectory);

    public async Task SendAsync(string to, string subject, string html, string text, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(_options.PickupDirectory))
        {
            Directory.CreateDirectory(_options.PickupDirectory);
            var fileName = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".html";
            var path = Path.Combine(_options.PickupDirectory, fileName);
            var header = "<!-- To: " + WebUtility.HtmlEncode(to) + " | Subject: " + WebUtility.HtmlEncode(subject) + " -->\n";
            await File.WriteAllTextAsync(path, header + html, ct);
            _log.LogInformation("Email '{Subject}' saved to {Path}", subject, path);
            return;
        }

        using var message = new MailMessage();
        message.From = new MailAddress(_options.From!);
        message.To.Add(to);
        message.Subject = subject;
        message.Body = text;
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, null, "text/html"));

        using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort);
        client.EnableSsl = _options.EnableSsl;
        if (!string.IsNullOrWhiteSpace(_options.SmtpUser))
            client.Credentials = new NetworkCredential(_options.SmtpUser, _options.SmtpPassword);

        await client.SendMailAsync(message, ct);
    }
}
