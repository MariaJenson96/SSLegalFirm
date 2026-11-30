using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

// Notes from the Court Diary menu. Each user sees only their own notes.
public class NoteService
{
    public const int MaxLength = 10000;

    private readonly SqlConnectionFactory _db;

    public NoteService(SqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<List<NoteSummary>> ListAsync(Guid userId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Note_List");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var notes = new List<NoteSummary>();
        while (await reader.ReadAsync(ct))
        {
            notes.Add(new NoteSummary
            {
                NoteId = (Guid)reader["NoteId"],
                Preview = (string)reader["Preview"],
                BodyLength = Convert.ToInt32(reader["BodyLength"]),
                CreatedAt = (DateTime)reader["CreatedAt"],
                UpdatedAt = (DateTime)reader["UpdatedAt"]
            });
        }
        return notes;
    }

    public async Task<Note?> GetAsync(Guid userId, Guid noteId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Note_Get");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@NoteId", SqlDbType.UniqueIdentifier).Value = noteId;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);
        if (!await reader.ReadAsync(ct))
            return null;

        return new Note
        {
            NoteId = (Guid)reader["NoteId"],
            Body = (string)reader["Body"],
            CreatedAt = (DateTime)reader["CreatedAt"],
            UpdatedAt = (DateTime)reader["UpdatedAt"],
            RowVersion = (byte[])reader["RowVersion"]
        };
    }

    // Adds a note (noteId = null) or updates one. The text is saved exactly as typed.
    public async Task<Guid> SaveAsync(Guid userId, Guid? noteId, string? body, byte[]? rowVersion, CancellationToken ct)
    {
        var error = Validate(body);
        if (error != null)
            throw new BusinessRuleException(BusinessRuleException.NoteLength, error);

        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Note_Save");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@NoteId", SqlDbType.UniqueIdentifier).Value = Db.Value(noteId);
        cmd.Parameters.Add("@Body", SqlDbType.NVarChar, -1).Value = body;
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = Db.Value(rowVersion);
        var savedId = Db.AddOutput(cmd, "@SavedNoteId", SqlDbType.UniqueIdentifier);
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        if ((int)rows.Value == 0)
            throw new ConcurrencyException("This note was changed on another tab or device. Reopen it to continue.");
        return (Guid)savedId.Value;
    }

    public async Task DeleteAsync(Guid userId, Guid noteId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Note_SoftDelete");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@NoteId", SqlDbType.UniqueIdentifier).Value = noteId;

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    public static string? Validate(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return "Type something before saving.";
        if (body.Length > MaxLength)
            return "A note can be up to 10,000 characters.";
        return null;
    }
}
