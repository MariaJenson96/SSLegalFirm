namespace CourtDiary.Core.Models;

public class PushSubscriptionInfo
{
    public string Endpoint { get; set; } = "";
    public string P256dh { get; set; } = "";
    public string Auth { get; set; } = "";
    public string? UserAgent { get; set; }
}

public class PushMessage
{
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Url { get; set; } = "/";
    public string Tag { get; set; } = "";
}

public enum PushResult { Sent, Gone, Failed, Disabled }

public class DigestRecipient
{
    public Guid UserId { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public bool EmailDigest { get; set; }
    public bool PushDigest { get; set; }
}

public class DigestItems
{
    public List<HearingListItem> Hearings { get; set; } = [];
    public List<TaskItem> Tasks { get; set; } = [];

    public bool IsEmpty => Hearings.Count == 0 && Tasks.Count == 0;
}

public class EmailContent
{
    public string Subject { get; set; } = "";
    public string Html { get; set; } = "";
    public string Text { get; set; } = "";
}
