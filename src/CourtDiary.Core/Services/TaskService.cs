using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;

namespace CourtDiary.Core.Services;

public class TaskService
{
    private readonly ITaskRepository _tasks;

    public TaskService(ITaskRepository tasks)
    {
        _tasks = tasks;
    }

    public Task<List<TaskItem>> ListAsync(Guid userId, TaskView view, Guid? caseId, CancellationToken ct)
    {
        return _tasks.ListAsync(userId, view, caseId, ct);
    }

    public Task<Guid> SaveAsync(Guid userId, TaskForm form, CancellationToken ct)
    {
        form.Title = form.Title.Trim();
        return _tasks.SaveAsync(userId, form, ct);
    }

    public Task CompleteAsync(Guid userId, Guid taskId, bool done, CancellationToken ct)
    {
        return _tasks.CompleteAsync(userId, taskId, done, ct);
    }

    public Task DeleteAsync(Guid userId, Guid taskId, CancellationToken ct)
    {
        return _tasks.DeleteAsync(userId, taskId, ct);
    }
}
