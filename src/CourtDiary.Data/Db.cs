using System.Data;
using CourtDiary.Core.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace CourtDiary.Data;

public sealed class SqlConnectionFactory(IConfiguration config)
{
    private readonly string _cs = config.GetConnectionString("CourtDiary")
        ?? throw new InvalidOperationException("Connection string 'CourtDiary' is missing.");

    public SqlConnection Create() => new(_cs);
}

/// <summary>
/// Shared plumbing for repositories: one pooled connection per call, one stored procedure per command,
/// typed parameters, and SQL business errors (50001+) turned into <see cref="BusinessRuleException"/>.
/// </summary>
public abstract class Repository(SqlConnectionFactory db)
{
    protected async Task<T> RunAsync<T>(string procedure, Action<SqlParameterCollection> parameters,
        Func<SqlCommand, CancellationToken, Task<T>> body, CancellationToken ct)
    {
        await using var conn = db.Create();
        await using var cmd = new SqlCommand(procedure, conn) { CommandType = CommandType.StoredProcedure, CommandTimeout = 30 };
        parameters(cmd.Parameters);
        try
        {
            await conn.OpenAsync(ct);
            return await body(cmd, ct);
        }
        catch (SqlException ex) when (ex.Number >= 50000)
        {
            throw new BusinessRuleException(ex.Number, ex.Message);
        }
    }

    protected Task RunAsync(string procedure, Action<SqlParameterCollection> parameters, CancellationToken ct) =>
        RunAsync(procedure, parameters, async (cmd, t) => await cmd.ExecuteNonQueryAsync(t), ct);

    protected Task<List<T>> QueryAsync<T>(string procedure, Action<SqlParameterCollection> parameters,
        Func<SqlDataReader, Func<SqlDataReader, T>> mapperFactory, CancellationToken ct) =>
        RunAsync(procedure, parameters, async (cmd, t) =>
        {
            await using var r = await cmd.ExecuteReaderAsync(t);
            var list = new List<T>();
            if (!r.HasRows) return list;
            var map = mapperFactory(r);           // column ordinals looked up once per reader
            while (await r.ReadAsync(t)) list.Add(map(r));
            return list;
        }, ct);

    /// <summary>Runs an update that reports @RowsAffected; zero means the RowVersion no longer matches.</summary>
    protected Task RunConcurrentAsync(string procedure, Action<SqlParameterCollection> parameters, CancellationToken ct) =>
        RunAsync(procedure, p =>
        {
            parameters(p);
            p.Add("@RowsAffected", SqlDbType.Int).Direction = ParameterDirection.Output;
        }, async (cmd, t) =>
        {
            await cmd.ExecuteNonQueryAsync(t);
            if ((int)cmd.Parameters["@RowsAffected"].Value == 0) throw new ConcurrencyException();
            return 0;
        }, ct);
}

internal static class SqlExtensions
{
    public static SqlParameter Guid(this SqlParameterCollection p, string name, Guid? value) =>
        p.Add(new SqlParameter(name, SqlDbType.UniqueIdentifier) { Value = (object?)value ?? DBNull.Value });

    public static SqlParameter NVarChar(this SqlParameterCollection p, string name, string? value, int size) =>
        p.Add(new SqlParameter(name, SqlDbType.NVarChar, size) { Value = (object?)value ?? DBNull.Value });

    public static SqlParameter VarChar(this SqlParameterCollection p, string name, string? value, int size) =>
        p.Add(new SqlParameter(name, SqlDbType.VarChar, size) { Value = (object?)value ?? DBNull.Value });

    public static SqlParameter Char(this SqlParameterCollection p, string name, string? value, int size) =>
        p.Add(new SqlParameter(name, SqlDbType.Char, size) { Value = (object?)value ?? DBNull.Value });

    public static SqlParameter TinyInt(this SqlParameterCollection p, string name, byte? value) =>
        p.Add(new SqlParameter(name, SqlDbType.TinyInt) { Value = (object?)value ?? DBNull.Value });

    public static SqlParameter SmallInt(this SqlParameterCollection p, string name, short? value) =>
        p.Add(new SqlParameter(name, SqlDbType.SmallInt) { Value = (object?)value ?? DBNull.Value });

    public static SqlParameter Int(this SqlParameterCollection p, string name, int value) =>
        p.Add(new SqlParameter(name, SqlDbType.Int) { Value = value });

    public static SqlParameter Bit(this SqlParameterCollection p, string name, bool value) =>
        p.Add(new SqlParameter(name, SqlDbType.Bit) { Value = value });

    public static SqlParameter Date(this SqlParameterCollection p, string name, DateOnly? value) =>
        p.Add(new SqlParameter(name, SqlDbType.Date) { Value = value is { } d ? d.ToDateTime(System.TimeOnly.MinValue) : DBNull.Value });

    public static SqlParameter Time(this SqlParameterCollection p, string name, System.TimeOnly value) =>
        p.Add(new SqlParameter(name, SqlDbType.Time) { Scale = 0, Value = value.ToTimeSpan() });

    public static SqlParameter DateTimeOffset(this SqlParameterCollection p, string name, DateTimeOffset value) =>
        p.Add(new SqlParameter(name, SqlDbType.DateTimeOffset) { Scale = 0, Value = value });

    public static SqlParameter RowVersion(this SqlParameterCollection p, byte[]? value) =>
        p.Add(new SqlParameter("@RowVersion", SqlDbType.Binary, 8) { Value = (object?)value ?? DBNull.Value });

    public static SqlParameter OutGuid(this SqlParameterCollection p, string name) =>
        p.Add(new SqlParameter(name, SqlDbType.UniqueIdentifier) { Direction = ParameterDirection.Output });

    public static string? StrN(this SqlDataReader r, int o) => r.IsDBNull(o) ? null : r.GetString(o);
    public static Guid? GuidN(this SqlDataReader r, int o) => r.IsDBNull(o) ? null : r.GetGuid(o);
    public static short? Int16N(this SqlDataReader r, int o) => r.IsDBNull(o) ? null : r.GetInt16(o);
    public static System.DateOnly DateOnly(this SqlDataReader r, int o) => System.DateOnly.FromDateTime(r.GetDateTime(o));
    public static System.DateOnly? DateOnlyN(this SqlDataReader r, int o) => r.IsDBNull(o) ? null : System.DateOnly.FromDateTime(r.GetDateTime(o));
    public static DateTime? DateTimeN(this SqlDataReader r, int o) => r.IsDBNull(o) ? null : r.GetDateTime(o);
    public static System.TimeOnly TimeOnly(this SqlDataReader r, int o) => System.TimeOnly.FromTimeSpan(r.GetTimeSpan(o));
    public static byte[] Bytes(this SqlDataReader r, int o) => (byte[])r.GetValue(o);
}
