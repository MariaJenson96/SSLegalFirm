namespace CourtDiary.Web.Infrastructure;

public enum ToastKind { Info, Success, Error, Reminder }

public sealed record Toast(Guid Id, ToastKind Kind, string Title, string? Message, string? Link, string? LinkText);

/// <summary>Per-connection toast queue (black background, white text, gold icon).</summary>
public sealed class ToastService
{
    private readonly List<Toast> _toasts = [];
    public IReadOnlyList<Toast> Toasts => _toasts;
    public event Action? Changed;

    public void Success(string title, string? message = null) => Show(ToastKind.Success, title, message);
    public void Error(string title, string? message = null) => Show(ToastKind.Error, title, message, seconds: 8);
    public void Info(string title, string? message = null) => Show(ToastKind.Info, title, message);

    public void Show(ToastKind kind, string title, string? message = null, string? link = null, string? linkText = null, int seconds = 5)
    {
        var toast = new Toast(Guid.NewGuid(), kind, title, message, link, linkText);
        lock (_toasts) _toasts.Add(toast);
        Changed?.Invoke();
        if (seconds > 0)
            _ = Task.Delay(TimeSpan.FromSeconds(seconds)).ContinueWith(_ => Dismiss(toast.Id), TaskScheduler.Default);
    }

    public void Dismiss(Guid id)
    {
        lock (_toasts) _toasts.RemoveAll(t => t.Id == id);
        Changed?.Invoke();
    }
}

/// <summary>Opens and closes the Notes popup hosted in MainLayout, from any page.</summary>
public sealed class NotesState
{
    public bool IsOpen { get; private set; }
    public event Action? Changed;
    public void Open() { IsOpen = true; Changed?.Invoke(); }
    public void Close() { IsOpen = false; Changed?.Invoke(); }
}
