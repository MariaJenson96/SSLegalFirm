using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace CourtDiary.Web.Database;

public class SqlConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("CourtDiary")
            ?? throw new InvalidOperationException("Connection string 'CourtDiary' is missing.");
    }

    public SqlConnection Create()
    {
        return new SqlConnection(_connectionString);
    }
}
