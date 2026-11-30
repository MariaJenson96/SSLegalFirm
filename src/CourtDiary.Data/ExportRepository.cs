using System.Data;
using System.Globalization;
using System.Text;
using CourtDiary.Core.Abstractions;
using CsvHelper;

namespace CourtDiary.Data;

public class ExportRepository : IExportRepository
{
    private readonly SqlConnectionFactory _db;

    public ExportRepository(SqlConnectionFactory db)
    {
        _db = db;
    }

    // Writes every case and hearing of the user as CSV, row by row from the reader.
    public async Task WriteCasesCsvAsync(Guid userId, Stream output, CancellationToken ct)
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
