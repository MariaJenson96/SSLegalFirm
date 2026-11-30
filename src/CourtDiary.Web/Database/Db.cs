using System.Data;
using CourtDiary.Web.Models;
using Microsoft.Data.SqlClient;

namespace CourtDiary.Web.Database;

// Small helpers used by all repositories.
public static class Db
{
    public static SqlCommand Procedure(SqlConnection conn, string name)
    {
        return new SqlCommand(name, conn) { CommandType = CommandType.StoredProcedure };
    }

    // SQL needs DBNull instead of null.
    public static object Value(object? value)
    {
        return value ?? DBNull.Value;
    }

    public static object Date(DateOnly? date)
    {
        if (date == null)
            return DBNull.Value;
        return date.Value.ToDateTime(TimeOnly.MinValue);
    }

    public static DateOnly ToDate(object value)
    {
        return DateOnly.FromDateTime((DateTime)value);
    }

    public static DateOnly? ToNullableDate(object value)
    {
        if (value == DBNull.Value)
            return null;
        return DateOnly.FromDateTime((DateTime)value);
    }

    public static SqlParameter AddOutput(SqlCommand cmd, string name, SqlDbType type)
    {
        var p = cmd.Parameters.Add(name, type);
        p.Direction = ParameterDirection.Output;
        return p;
    }

    // Our procedures THROW errors 50001 and up with a message for the user.
    // Turn those into BusinessRuleException so the pages can show them.
    public static async Task<int> ExecuteAsync(SqlCommand cmd, CancellationToken ct)
    {
        try
        {
            return await cmd.ExecuteNonQueryAsync(ct);
        }
        catch (SqlException ex) when (ex.Number >= 50000)
        {
            throw new BusinessRuleException(ex.Number, ex.Message);
        }
    }

    public static async Task<SqlDataReader> ReadAsync(SqlCommand cmd, CancellationToken ct)
    {
        try
        {
            return await cmd.ExecuteReaderAsync(ct);
        }
        catch (SqlException ex) when (ex.Number >= 50000)
        {
            throw new BusinessRuleException(ex.Number, ex.Message);
        }
    }

    public static async Task<object?> ScalarAsync(SqlCommand cmd, CancellationToken ct)
    {
        try
        {
            return await cmd.ExecuteScalarAsync(ct);
        }
        catch (SqlException ex) when (ex.Number >= 50000)
        {
            throw new BusinessRuleException(ex.Number, ex.Message);
        }
    }

    // Updates return @RowsAffected = 0 when the RowVersion did not match.
    public static void CheckRowsAffected(SqlParameter rowsAffected)
    {
        if ((int)rowsAffected.Value == 0)
            throw new ConcurrencyException();
    }
}
