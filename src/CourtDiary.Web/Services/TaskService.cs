using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Forms;
using CourtDiary.Web.Models;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Web.Services;

public class TaskService
{
    private readonly SqlConnectionFactory _db;

    public TaskService(SqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<List<TaskItem>> ListAsync(Guid userId, TaskView view, Guid? caseId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Task_List");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@View", SqlDbType.TinyInt).Value = (byte)view;
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = Db.Value(caseId);

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);
        return await ReadTasksAsync(reader, ct);
    }

    // Also used by DigestService for the daily list.
    public static async Task<List<TaskItem>> ReadTasksAsync(SqlDataReader reader, CancellationToken ct)
    {
        var list = new List<TaskItem>();
        while (await reader.ReadAsync(ct))
        {
            list.Add(new TaskItem
            {
                TaskId = (Guid)reader["TaskId"],
                CaseId = reader["CaseId"] as Guid?,
                CaseNumber = reader["CaseNumber"] as string,
                Title = (string)reader["Title"],
                TaskType = (TaskType)(byte)reader["TaskType"],
                DueAt = (DateTimeOffset)reader["DueAt"],
                Done = (byte)reader["Status"] == 1,
                RowVersion = (byte[])reader["RowVersion"]
            });
        }
        return list;
    }

    public async Task<Guid> SaveAsync(Guid userId, TaskForm form, CancellationToken ct)
    {
        form.Title = form.Title.Trim();

        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Task_Save");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@TaskId", SqlDbType.UniqueIdentifier).Value = Db.Value(form.TaskId);
        cmd.Parameters.Add("@CaseId", SqlDbType.UniqueIdentifier).Value = Db.Value(form.CaseId);
        cmd.Parameters.Add("@Title", SqlDbType.NVarChar, 200).Value = form.Title;
        cmd.Parameters.Add("@TaskType", SqlDbType.TinyInt).Value = (byte)form.TaskType;
        cmd.Parameters.Add("@DueAt", SqlDbType.DateTimeOffset).Value = form.DueAt;
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = Db.Value(form.RowVersion);
        var savedId = Db.AddOutput(cmd, "@SavedTaskId", SqlDbType.UniqueIdentifier);
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
        return (Guid)savedId.Value;
    }

    public async Task CompleteAsync(Guid userId, Guid taskId, bool done, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Task_Complete");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@TaskId", SqlDbType.UniqueIdentifier).Value = taskId;
        cmd.Parameters.Add("@Done", SqlDbType.Bit).Value = done;

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    public async Task DeleteAsync(Guid userId, Guid taskId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Task_SoftDelete");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@TaskId", SqlDbType.UniqueIdentifier).Value = taskId;

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    // Marks due tasks as reminded and returns them, so each reminder is sent only once.
    public async Task<List<DueReminder>> ClaimDueAsync(DateTimeOffset now, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Task_DueForReminder");
        cmd.Parameters.Add("@Now", SqlDbType.DateTimeOffset).Value = now;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var list = new List<DueReminder>();
        while (await reader.ReadAsync(ct))
        {
            list.Add(new DueReminder
            {
                TaskId = (Guid)reader["TaskId"],
                UserId = (Guid)reader["UserId"],
                CaseId = reader["CaseId"] as Guid?,
                CaseNumber = reader["CaseNumber"] as string,
                Title = (string)reader["Title"],
                TaskType = (TaskType)(byte)reader["TaskType"],
                DueAt = (DateTimeOffset)reader["DueAt"],
                FullName = reader["FullName"] as string,
                AlertSound = (string)reader["AlertSound"]
            });
        }
        return list;
    }
}
