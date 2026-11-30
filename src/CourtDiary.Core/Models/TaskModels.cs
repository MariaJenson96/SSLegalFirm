namespace CourtDiary.Core.Models;

public class TaskItem
{
    public Guid TaskId { get; set; }
    public Guid? CaseId { get; set; }
    public string? CaseNumber { get; set; }
    public string Title { get; set; } = "";
    public TaskType TaskType { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public bool Done { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public class DueReminder
{
    public Guid TaskId { get; set; }
    public Guid UserId { get; set; }
    public Guid? CaseId { get; set; }
    public string? CaseNumber { get; set; }
    public string Title { get; set; } = "";
    public TaskType TaskType { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public string? FullName { get; set; }
    public string AlertSound { get; set; } = "chime";
}

public class NoteSummary
{
    public Guid NoteId { get; set; }
    public string Preview { get; set; } = "";
    public int BodyLength { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public string FirstLine
    {
        get
        {
            var line = Preview.Split('\n')[0].Trim();
            if (line.Length == 0)
                return "(blank first line)";
            if (line.Length > 80)
                return line.Substring(0, 80) + "…";
            return line;
        }
    }
}

public class Note
{
    public Guid NoteId { get; set; }
    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
