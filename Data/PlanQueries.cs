using Dapper;

public class PlanQueries
{
    private readonly IDbConnectionFactory _factory;

    public PlanQueries(IDbConnectionFactory factory)
    {
        _factory = factory;
    }

    public async Task InsertAsync(PlanRecord record)
    {
        using var conn = _factory.CreateConnection();

        const string sql = """
            INSERT INTO PlanRecords (DateTime, SerializedData)
            VALUES (@DateTime, @SerializedData)
        """;

        await conn.ExecuteAsync(sql, record);
    }

    public async Task<IEnumerable<PlanRecord>> GetAllAsync()
    {
        using var conn = _factory.CreateConnection();

        const string sql = """
            SELECT Id, DateTime, SerializedData
            FROM PlanRecords
        """;

        return await conn.QueryAsync<PlanRecord>(sql);
    }

    public async Task<long> CountAllAsync()
    {
        using var conn = _factory.CreateConnection();

        const string sql = """
            SELECT COUNT(*)
            FROM PlanRecords
        """;

        return await conn.ExecuteScalarAsync<long>(sql);
    }

    public async Task<int> UpdateAsync(PlanRecord record)
    {
        using var conn = _factory.CreateConnection();

        const string sql = """
            UPDATE PlanRecords
            SET DateTime = @DateTime,
                SerializedData = @SerializedData
            WHERE Id = @Id
        """;

        return await conn.ExecuteAsync(sql, record);
    }

    public async Task<int> DeleteAsync(long id)
    {
        using var conn = _factory.CreateConnection();

        const string sql = """
            DELETE FROM PlanRecords
            WHERE Id = @Id
        """;

        return await conn.ExecuteAsync(sql, new { Id = id });
    }
}
