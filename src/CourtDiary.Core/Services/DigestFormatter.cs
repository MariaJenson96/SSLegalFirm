using System.Net;
using System.Text;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

// Builds the daily list email (black header, gold date bar, hearings by court) and the push text.
public static class DigestFormatter
{
    public static EmailContent Email(string? name, DateOnly date, NotificationKind kind, DigestItems items, string baseUrl)
    {
        bool evening = kind == NotificationKind.EveningDigest;
        string heading = evening ? "Tomorrow's list" : "Today's list";
        var groups = HearingService.GroupByCourt(items.Hearings);

        var html = new StringBuilder();
        html.Append("<div style=\"font-family:Inter,Segoe UI,Arial,sans-serif;max-width:640px;margin:0 auto;color:#010101;background:#ffffff\">");
        html.Append("<div style=\"background:#010101;color:#ffffff;padding:20px 24px;font-family:Georgia,serif;font-size:22px;font-weight:600\">");
        html.Append("Court <span style=\"color:#C6A054\">Diary</span></div>");
        html.Append("<div style=\"background:#C6A054;color:#010101;padding:10px 24px;font-weight:600\">");
        html.Append(Encode(heading) + " · " + date.ToString("dddd, dd MMMM yyyy") + "</div>");
        html.Append("<div style=\"padding:20px 24px\">");

        html.Append("<p>Good " + (evening ? "evening" : "morning"));
        if (!string.IsNullOrWhiteSpace(name))
            html.Append(", " + Encode(name));
        html.Append(".</p>");

        foreach (var group in groups)
        {
            html.Append("<h3 style=\"font-size:16px;margin:20px 0 8px;border-bottom:1px solid #E6E6E6;padding-bottom:4px\">");
            html.Append(Encode(group.CourtName) + " (" + group.Items.Count + ")</h3>");
            html.Append("<table style=\"width:100%;border-collapse:collapse;font-size:14px\">");
            foreach (var h in group.Items)
            {
                html.Append("<tr><td style=\"padding:6px 8px 6px 0;font-weight:600;white-space:nowrap;vertical-align:top\">");
                html.Append(Encode(h.DisplayNumber) + "</td>");
                html.Append("<td style=\"padding:6px 0;vertical-align:top\">" + Encode(h.Parties));
                html.Append("<br><span style=\"color:#5C5C5C\">" + Encode(h.Purpose ?? h.Stage) + "</span></td></tr>");
            }
            html.Append("</table>");
        }

        if (items.Tasks.Count > 0)
        {
            html.Append("<h3 style=\"font-size:16px;margin:20px 0 8px;border-bottom:1px solid #E6E6E6;padding-bottom:4px\">Tasks</h3>");
            html.Append("<ul style=\"padding-left:18px;font-size:14px\">");
            foreach (var t in items.Tasks)
            {
                html.Append("<li>" + IndiaTime.ToIst(t.DueAt).ToString("h:mm tt") + " · " + Encode(t.Title));
                if (t.CaseNumber != null)
                    html.Append(" · " + Encode(t.CaseNumber));
                html.Append("</li>");
            }
            html.Append("</ul>");
        }

        html.Append("<p style=\"margin-top:24px\"><a href=\"" + Encode(baseUrl) + "/\" ");
        html.Append("style=\"background:#C6A054;color:#010101;padding:10px 18px;border-radius:8px;text-decoration:none;font-weight:600\">Open Court Diary</a></p>");
        html.Append("<p style=\"color:#5C5C5C;font-size:12px;margin-top:24px\">You get this email because the daily list is on in your Court Diary profile. ");
        html.Append("Change the time or turn it off under Profile.</p>");
        html.Append("</div></div>");

        // Plain text version for mail apps that do not show HTML.
        var text = new StringBuilder();
        text.AppendLine(heading + " · " + date.ToString("dddd, dd MMMM yyyy"));
        foreach (var group in groups)
        {
            text.AppendLine();
            text.AppendLine(group.CourtName + " (" + group.Items.Count + ")");
            foreach (var h in group.Items)
                text.AppendLine("  " + h.DisplayNumber + "  " + h.Parties + "  " + (h.Purpose ?? h.Stage));
        }
        if (items.Tasks.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("Tasks");
            foreach (var t in items.Tasks)
                text.AppendLine("  " + IndiaTime.ToIst(t.DueAt).ToString("h:mm tt") + "  " + t.Title);
        }
        text.AppendLine();
        text.AppendLine(baseUrl + "/");

        return new EmailContent
        {
            Subject = heading + ": " + Count(items.Hearings.Count, "hearing") + ", " + date.ToString("ddd dd MMM yyyy"),
            Html = html.ToString(),
            Text = text.ToString()
        };
    }

    public static PushMessage Push(DateOnly date, NotificationKind kind, DigestItems items)
    {
        bool evening = kind == NotificationKind.EveningDigest;

        string title = (evening ? "Tomorrow" : "Today") + ": " + Count(items.Hearings.Count, "hearing");
        if (items.Tasks.Count > 0)
            title += ", " + Count(items.Tasks.Count, "task");

        string body;
        if (items.Hearings.Count == 0)
        {
            body = string.Join(" · ", items.Tasks.Take(3).Select(t => t.Title));
        }
        else
        {
            var parts = HearingService.GroupByCourt(items.Hearings).Select(g => g.CourtName + ": " + g.Items.Count);
            body = string.Join(" · ", parts);
        }

        return new PushMessage
        {
            Title = title,
            Body = body,
            Url = evening ? "/calendar?day=" + date.ToString("yyyy-MM-dd") : "/",
            Tag = "digest-" + date.ToString("yyyyMMdd") + "-" + (int)kind
        };
    }

    private static string Count(int n, string word)
    {
        return n == 1 ? "1 " + word : n + " " + word + "s";
    }

    private static string Encode(string? value)
    {
        return WebUtility.HtmlEncode(value ?? "");
    }
}
