using System.Data;
using System.Globalization;
using System.Text;
using CourtDiary.Web.Database;
using CourtDiary.Web.Forms;
using CourtDiary.Web.Models;
using CsvHelper;

namespace CourtDiary.Web.Services;

// The signed-in user's account: details, settings, sign out everywhere, export and delete.
public class ProfileService
{
    private readonly SqlConnectionFactory _db;

    public ProfileService(SqlConnectionFactory db)
    {
        _db = db;
    }

    public async Task<UserProfile?> GetAsync(Guid userId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_User_Get");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);
        if (!await reader.ReadAsync(ct))
            return null;

        return new UserProfile
        {
            UserId = (Guid)reader["UserId"],
            MobileNumber = (string)reader["MobileNumber"],
            FullName = reader["FullName"] as string,
            Email = reader["Email"] as string,
            EnrolmentNo = reader["EnrolmentNo"] as string,
            PrimaryCourts = reader["PrimaryCourts"] as string,
            ChamberAddress = reader["ChamberAddress"] as string,
            DigestTime = TimeOnly.FromTimeSpan((TimeSpan)reader["DigestTime"]),
            EmailDigest = (bool)reader["EmailDigest"],
            PushDigest = (bool)reader["PushDigest"],
            EveningDigest = (bool)reader["EveningDigest"],
            EveningTime = TimeOnly.FromTimeSpan((TimeSpan)reader["EveningTime"]),
            AlertSound = (string)reader["AlertSound"],
            Role = (UserRole)(byte)reader["Role"],
            SecurityStamp = (Guid)reader["SecurityStamp"],
            ConsentVersion = (string)reader["ConsentVersion"],
            ConsentAt = (DateTime)reader["ConsentAt"],
            CreatedAt = (DateTime)reader["CreatedAt"],
            RowVersion = (byte[])reader["RowVersion"]
        };
    }

    public async Task UpdateProfileAsync(Guid userId, ProfileForm form, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_User_UpdateProfile");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = Db.Value(form.FullName);
        cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 256).Value = Db.Value(form.Email);
        cmd.Parameters.Add("@EnrolmentNo", SqlDbType.NVarChar, 50).Value = Db.Value(form.EnrolmentNo);
        cmd.Parameters.Add("@PrimaryCourts", SqlDbType.NVarChar, 300).Value = Db.Value(form.PrimaryCourts);
        cmd.Parameters.Add("@ChamberAddress", SqlDbType.NVarChar, 400).Value = Db.Value(form.ChamberAddress);
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = form.RowVersion;
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
    }

    public async Task UpdateSettingsAsync(Guid userId, SettingsForm form, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_User_UpdateSettings");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@DigestTime", SqlDbType.Time).Value = form.DigestTime.ToTimeSpan();
        cmd.Parameters.Add("@EmailDigest", SqlDbType.Bit).Value = form.EmailDigest;
        cmd.Parameters.Add("@PushDigest", SqlDbType.Bit).Value = form.PushDigest;
        cmd.Parameters.Add("@EveningDigest", SqlDbType.Bit).Value = form.EveningDigest;
        cmd.Parameters.Add("@EveningTime", SqlDbType.Time).Value = form.EveningTime.ToTimeSpan();
        cmd.Parameters.Add("@AlertSound", SqlDbType.VarChar, 20).Value = form.AlertSound;
        cmd.Parameters.Add("@RowVersion", SqlDbType.Binary, 8).Value = form.RowVersion;
        var rows = Db.AddOutput(cmd, "@RowsAffected", SqlDbType.Int);

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
        Db.CheckRowsAffected(rows);
    }

    // Gives the user a new security stamp, which ends the sessions on all other devices.
    public async Task SignOutEverywhereAsync(Guid userId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_User_SignOutEverywhere");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    // Deletes the account and all its data straight away.
    public async Task DeleteAccountAsync(Guid userId, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_User_Delete");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;

        await conn.OpenAsync(ct);
        await Db.ExecuteAsync(cmd, ct);
    }

    // Writes every case and hearing of the user as CSV, row by row from the reader.
    public async Task ExportCsvAsync(Guid userId, Stream output, CancellationToken ct)
    {
        using var conn = _db.Create();
        using var cmd = Db.Procedure(conn, "dbo.usp_Export_Cases");
        cmd.Parameters.Add("@UserId", SqlDbType.UniqueIdentifier).Value = userId;

        await conn.OpenAsync(ct);
        using var reader = await Db.ReadAsync(cmd, ct);

        // UTF-8 with BOM so Excel shows Tamil and Hindi names correctly.
        await using var writer = new StreamWriter(output, new UTF8Encoding(true), 65536, leaveOpen: true);

        // Escape cells like "=HYPERLINK(...)" so Excel does not run them as formulas.
        var options = new CsvWriterOptions { Injection = CsvInjection.Escape, FormatProvider = CultureInfo.InvariantCulture };
        await using var csv = CsvWriter.Create(writer, options, true);

        for (int i = 0; i < reader.FieldCount; i++)
            csv.WriteField(reader.GetName(i));
        await csv.EndRecordAsync(ct);

        while (await reader.ReadAsync(ct))
        {
            for (int i = 0; i < reader.FieldCount; i++)
            {
                var value = reader.GetValue(i);
                if (value == DBNull.Value)
                    csv.WriteField("");
                else if (value is DateTime date)
                    csv.WriteField(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                else
                    csv.WriteField(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
            await csv.EndRecordAsync(ct);
        }

        await csv.FlushAsync(ct);
    }
}
