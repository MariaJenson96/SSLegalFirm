namespace CourtDiary.Web.Models;

public class DigestRecipient
{
    public Guid UserId { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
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
