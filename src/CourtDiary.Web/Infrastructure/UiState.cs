namespace CourtDiary.Web.Infrastructure;

public enum ToastKind { Info, Success, Error, Reminder }

public class Toast
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ToastKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string? Message { get; set; }
    public string? Link { get; set; }
    public string? LinkText { get; set; }
}

// Toast messages for one browser tab (one Blazor circuit).
public class ToastService
{
    private readonly List<Toast> _toasts = new();

    public event Action? Changed;

    public List<Toast> Toasts
    {
        get { lock (_toasts) return _toasts.ToList(); }
    }

    public void Success(string title, string? message = null) => Show(ToastKind.Success, title, message);
    public void Info(string title, string? message = null) => Show(ToastKind.Info, title, message);
    public void Error(string title, string? message = null) => Show(ToastKind.Error, title, message, seconds: 8);

    // seconds = 0 keeps the toast until the user closes it.
    public void Show(ToastKind kind, string title, string? message = null, string? link = null, string? linkText = null, int seconds = 5)
    {
        var toast = new Toast { Kind = kind, Title = title, Message = message, Link = link, LinkText = linkText };
        lock (_toasts)
            _toasts.Add(toast);
        Changed?.Invoke();

        if (seconds > 0)
            _ = HideLaterAsync(toast.Id, seconds);
    }

    public void Dismiss(Guid id)
    {
        lock (_toasts)
            _toasts.RemoveAll(t => t.Id == id);
        Changed?.Invoke();
    }

    private async Task HideLaterAsync(Guid id, int seconds)
    {
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        Dismiss(id);
    }
}

// Opens and closes the Notes popup from any page.
public class NotesState
{
    public bool IsOpen { get; private set; }
    public event Action? Changed;

    public void Open()
    {
        IsOpen = true;
        Changed?.Invoke();
    }

    public void Close()
    {
        IsOpen = false;
        Changed?.Invoke();
    }
}
