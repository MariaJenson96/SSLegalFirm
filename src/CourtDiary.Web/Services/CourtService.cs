using System.Data;
using CourtDiary.Web.Database;
using CourtDiary.Web.Forms;
using CourtDiary.Web.Models;

namespace CourtDiary.Web.Services;

// The court list: system courts (managed on the Admin page) plus each user's own custom courts.
public class CourtService
{
    private readonly SqlConnectionFactory _db;

    public CourtService(SqlConnectionFactory db)
    {
        _db = db;
    }

    // userId = null and systemOnly = true gives only the system list (Admin page).
    public async Task<List<Court>> ListAsync(Guid? userId, bool systemOnly, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Court_List");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = Db.Value(userId);
        cmd.Parameters.Add("@SystemOnly", SqlDbType.Bit).Value = systemOnly;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        var courts = new List<Court>();
        while (await reader.ReadAsync(ct))
        {
            courts.Add(new Court
            {
                CourtId = (Guid)reader["CourtId"],
                OwnerUserId = reader["UserId"] as Guid?,
                Name = (string)reader["Name"],
                CourtType = (CourtType)(byte)reader["CourtType"],
                CourtLevel = (CourtLevel)(byte)reader["CourtLevel"],
                District = reader["District"] as string,
                State = reader["State"] as string
            });
        }
        return courts;
    }

    // isSystem = true adds to the system list (Admin). Otherwise it is a custom court for userId.
    public async Task<Guid> CreateAsync(Guid? userId, bool isSystem, CourtForm form, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Court_Create");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = Db.Value(userId);
        cmd.Parameters.Add("@IsSystem", SqlDbType.Bit).Value = isSystem;
        cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 150).Value = form.Name.Trim();
        cmd.Parameters.Add("@CourtType", SqlDbType.TinyInt).Value = (byte)form.CourtType;
        cmd.Parameters.Add("@District", SqlDbType.NVarChar, 100).Value = Db.Value(form.District?.Trim());
        cmd.Parameters.Add("@State", SqlDbType.NVarChar, 100).Value = Db.Value(form.State?.Trim());
        var courtId = Db.AddOutput(cmd, "@CourtId", SqlDbType.UniqueIdentifier);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        return (Guid)courtId.Value;
    }

    public async Task DeleteAsync(Guid? userId, bool isSystem, Guid courtId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Court_SoftDelete");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = Db.Value(userId);
        cmd.Parameters.Add("@IsSystem", SqlDbType.Bit).Value = isSystem;
        cmd.Parameters.Add("@CourtId", SqlDbType.UniqueIdentifier).Value = courtId;

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }
}
