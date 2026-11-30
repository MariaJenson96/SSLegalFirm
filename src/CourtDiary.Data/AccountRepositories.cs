using System.Data;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;
using CourtDiary.Core.Models;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Data;

public sealed class AuthRepository(SqlConnectionFactory db) : Repository(db), IAuthRepository
{
    public Task<bool> CreateOtpAsync(string mobile, string code, CancellationToken ct) =>
        RunAsync("dbo.usp_Otp_Create", p =>
        {
            p.VarChar("@MobileNumber", mobile, 15);
            p.VarChar("@Code", code, 6);
        }, async (cmd, t) => (bool)(await cmd.ExecuteScalarAsync(t))!, ct);

    public async Task<SignedInUser> VerifyOtpAsync(string mobile, string code, string? consentVersion, CancellationToken ct)
    {
        var rows = await QueryAsync<SignedInUser>("dbo.usp_Otp_Verify", p =>
        {
            p.VarChar("@MobileNumber", mobile, 15);
            p.VarChar("@Code", code, 6);
            p.VarChar("@ConsentVersion", consentVersion, 10);
        }, (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("UserId"), oMob = r.GetOrdinal("MobileNumber"), oName = r.GetOrdinal("FullName"),
                oRole = r.GetOrdinal("Role"), oStamp = r.GetOrdinal("SecurityStamp");
            return (SqlDataReader x) => new SignedInUser(x.GetGuid(oId), x.GetString(oMob), x.StrN(oName), (UserRole)x.GetByte(oRole), x.GetGuid(oStamp));
        }, ct);
        return rows.Single();
    }
}

public sealed class UserRepository(SqlConnectionFactory db) : Repository(db), IUserRepository
{
    public async Task<UserProfile?> GetAsync(Guid userId, CancellationToken ct)
    {
        var rows = await QueryAsync<UserProfile>("dbo.usp_User_Get", p => p.Guid("@UserId", userId), (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("UserId"), oMob = r.GetOrdinal("MobileNumber"), oName = r.GetOrdinal("FullName"),
                oEmail = r.GetOrdinal("Email"), oEnr = r.GetOrdinal("EnrolmentNo"), oPc = r.GetOrdinal("PrimaryCourts"),
                oAddr = r.GetOrdinal("ChamberAddress"), oDt = r.GetOrdinal("DigestTime"), oEd = r.GetOrdinal("EmailDigest"),
                oPd = r.GetOrdinal("PushDigest"), oEv = r.GetOrdinal("EveningDigest"), oEt = r.GetOrdinal("EveningTime"),
                oSnd = r.GetOrdinal("AlertSound"), oRole = r.GetOrdinal("Role"), oStamp = r.GetOrdinal("SecurityStamp"),
                oCv = r.GetOrdinal("ConsentVersion"), oCa = r.GetOrdinal("ConsentAt"), oCr = r.GetOrdinal("CreatedAt"),
                oRv = r.GetOrdinal("RowVersion");
            return (SqlDataReader x) => new UserProfile(x.GetGuid(oId), x.GetString(oMob), x.StrN(oName), x.StrN(oEmail), x.StrN(oEnr),
                x.StrN(oPc), x.StrN(oAddr), x.TimeOnly(oDt), x.GetBoolean(oEd), x.GetBoolean(oPd), x.GetBoolean(oEv),
                x.TimeOnly(oEt), x.GetString(oSnd), (UserRole)x.GetByte(oRole), x.GetGuid(oStamp), x.GetString(oCv),
                x.GetDateTime(oCa), x.GetDateTime(oCr), x.Bytes(oRv));
        }, ct);
        return rows.FirstOrDefault();
    }

    public Task UpdateProfileAsync(Guid userId, ProfileForm f, CancellationToken ct) =>
        RunConcurrentAsync("dbo.usp_User_UpdateProfile", p =>
        {
            p.Guid("@UserId", userId);
            p.NVarChar("@FullName", f.FullName, 100);
            p.NVarChar("@Email", f.Email, 256);
            p.NVarChar("@EnrolmentNo", f.EnrolmentNo, 50);
            p.NVarChar("@PrimaryCourts", f.PrimaryCourts, 300);
            p.NVarChar("@ChamberAddress", f.ChamberAddress, 400);
            p.RowVersion(f.RowVersion);
        }, ct);

    public Task UpdateSettingsAsync(Guid userId, SettingsForm f, CancellationToken ct) =>
        RunConcurrentAsync("dbo.usp_User_UpdateSettings", p =>
        {
            p.Guid("@UserId", userId);
            p.Time("@DigestTime", f.DigestTime);
            p.Bit("@EmailDigest", f.EmailDigest);
            p.Bit("@PushDigest", f.PushDigest);
            p.Bit("@EveningDigest", f.EveningDigest);
            p.Time("@EveningTime", f.EveningTime);
            p.VarChar("@AlertSound", f.AlertSound, 20);
            p.RowVersion(f.RowVersion);
        }, ct);

    public Task SignOutEverywhereAsync(Guid userId, CancellationToken ct) =>
        RunAsync("dbo.usp_User_SignOutEverywhere", p => p.Guid("@UserId", userId), ct);

    public Task DeleteAsync(Guid userId, CancellationToken ct) =>
        RunAsync("dbo.usp_User_Delete", p => p.Guid("@UserId", userId), ct);
}

public sealed class CourtRepository(SqlConnectionFactory db) : Repository(db), ICourtRepository
{
    public async Task<IReadOnlyList<Court>> ListAsync(Guid? userId, bool systemOnly, CancellationToken ct) =>
        await QueryAsync<Court>("dbo.usp_Court_List", p =>
        {
            p.Guid("@UserId", userId);
            p.Bit("@SystemOnly", systemOnly);
        }, (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("CourtId"), oUser = r.GetOrdinal("UserId"), oName = r.GetOrdinal("Name"),
                oType = r.GetOrdinal("CourtType"), oLevel = r.GetOrdinal("CourtLevel"), oDist = r.GetOrdinal("District"),
                oState = r.GetOrdinal("State");
            return (SqlDataReader x) => new Court(x.GetGuid(oId), x.GuidN(oUser), x.GetString(oName), (CourtType)x.GetByte(oType),
                (CourtLevel)x.GetByte(oLevel), x.StrN(oDist), x.StrN(oState));
        }, ct);

    public Task<Guid> CreateAsync(Guid? userId, bool isSystem, CourtForm f, CancellationToken ct) =>
        RunAsync("dbo.usp_Court_Create", p =>
        {
            p.Guid("@UserId", userId);
            p.Bit("@IsSystem", isSystem);
            p.NVarChar("@Name", f.Name?.Trim(), 150);
            p.TinyInt("@CourtType", (byte)f.CourtType);
            p.NVarChar("@District", f.District?.Trim(), 100);
            p.NVarChar("@State", f.State?.Trim(), 100);
            p.OutGuid("@CourtId");
        }, async (cmd, t) =>
        {
            await cmd.ExecuteNonQueryAsync(t);
            return (Guid)cmd.Parameters["@CourtId"].Value;
        }, ct);

    public Task DeleteAsync(Guid? userId, bool isSystem, Guid courtId, CancellationToken ct) =>
        RunAsync("dbo.usp_Court_SoftDelete", p =>
        {
            p.Guid("@UserId", userId);
            p.Bit("@IsSystem", isSystem);
            p.Guid("@CourtId", courtId);
        }, ct);
}

public sealed class AdminRepository(SqlConnectionFactory db) : Repository(db), IAdminRepository
{
    public async Task<AdminStats> StatsAsync(CancellationToken ct)
    {
        var rows = await QueryAsync<AdminStats>("dbo.usp_Admin_Stats", _ => { }, (SqlDataReader r) =>
            (SqlDataReader x) => new AdminStats(x.GetInt32(0), x.GetInt32(1), x.GetInt32(2), x.GetInt32(3), x.GetInt32(4), x.GetInt32(5), x.GetInt32(6)), ct);
        return rows.Single();
    }

    public async Task<IReadOnlyList<AdminUserRow>> LookupAsync(string term, CancellationToken ct) =>
        await QueryAsync<AdminUserRow>("dbo.usp_Admin_UserLookup", p => p.NVarChar("@Term", term, 100), (SqlDataReader r) =>
        {
            int oId = r.GetOrdinal("UserId"), oMob = r.GetOrdinal("MobileNumber"), oName = r.GetOrdinal("FullName"),
                oEmail = r.GetOrdinal("Email"), oEnr = r.GetOrdinal("EnrolmentNo"), oRole = r.GetOrdinal("Role"),
                oCr = r.GetOrdinal("CreatedAt"), oLast = r.GetOrdinal("LastSignInAt"), oCases = r.GetOrdinal("CaseCount"),
                oPush = r.GetOrdinal("PushCount");
            return (SqlDataReader x) => new AdminUserRow(x.GetGuid(oId), x.GetString(oMob), x.StrN(oName), x.StrN(oEmail), x.StrN(oEnr),
                (UserRole)x.GetByte(oRole), x.GetDateTime(oCr), x.DateTimeN(oLast), x.GetInt32(oCases), x.GetInt32(oPush));
        }, ct);

    public Task SetRoleAsync(Guid userId, UserRole role, CancellationToken ct) =>
        RunAsync("dbo.usp_Admin_SetRole", p =>
        {
            p.Guid("@UserId", userId);
            p.TinyInt("@Role", (byte)role);
        }, ct);
}

public sealed class MaintenanceRepository(SqlConnectionFactory db) : Repository(db), IMaintenanceRepository
{
    private readonly SqlConnectionFactory _db = db;

    public Task<int> PurgeAsync(int days, CancellationToken ct) =>
        RunAsync("dbo.usp_Purge_Run", p => p.Int("@Days", days),
            async (cmd, t) => (int)(await cmd.ExecuteScalarAsync(t))!, ct);

    public Task<bool> PingAsync(CancellationToken ct) =>
        RunAsync("dbo.usp_Health_Check", _ => { }, async (cmd, t) => (int)(await cmd.ExecuteScalarAsync(t))! == 1, ct);

    public async Task<bool> RunExclusiveAsync(string lockName, Func<CancellationToken, Task> work, CancellationToken ct)
    {
        // A session-owned app lock lives as long as this connection, so only one instance runs the job.
        await using var conn = _db.Create();
        await conn.OpenAsync(ct);
        await using (var cmd = new SqlCommand("sp_getapplock", conn) { CommandType = CommandType.StoredProcedure })
        {
            cmd.Parameters.NVarChar("@Resource", "CourtDiary." + lockName, 255);
            cmd.Parameters.VarChar("@LockMode", "Exclusive", 32);
            cmd.Parameters.VarChar("@LockOwner", "Session", 32);
            cmd.Parameters.Int("@LockTimeout", 0);
            var ret = cmd.Parameters.Add("@Result", SqlDbType.Int);
            ret.Direction = ParameterDirection.ReturnValue;
            await cmd.ExecuteNonQueryAsync(ct);
            if ((int)ret.Value < 0) return false;
        }
        await work(ct);
        return true;
    }
}
