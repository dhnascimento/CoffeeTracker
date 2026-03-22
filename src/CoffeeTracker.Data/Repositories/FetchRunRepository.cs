using CoffeeTracker.Core.Interfaces;
using CoffeeTracker.Core.Models;
using Dapper;

namespace CoffeeTracker.Data.Repositories;

public class FetchRunRepository : IFetchRunRepository
{
    private readonly DbConnectionFactory _dbFactory;

    public FetchRunRepository(DbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<int> CreateAsync(FetchRun run)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO FetchRuns (StartedAt, TotalSources)
            VALUES (@StartedAt, @TotalSources)
            RETURNING Id";

        return await connection.ExecuteScalarAsync<int>(sql, new
        {
            StartedAt = run.StartedAt.ToString("o"),
            run.TotalSources
        });
    }

    public async Task UpdateCompletionAsync(int id, int successCount, int failureCount, string? errorDetails)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            UPDATE FetchRuns
            SET CompletedAt = datetime('now'),
                SuccessCount = @SuccessCount,
                FailureCount = @FailureCount,
                ErrorDetails = @ErrorDetails
            WHERE Id = @Id";

        await connection.ExecuteAsync(sql, new
        {
            Id = id,
            SuccessCount = successCount,
            FailureCount = failureCount,
            ErrorDetails = errorDetails
        });
    }

    public async Task<IEnumerable<FetchRun>> GetRecentAsync(int count = 10)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryAsync<FetchRun>(@"
            SELECT * FROM FetchRuns
            ORDER BY StartedAt DESC
            LIMIT @Count",
            new { Count = count });
    }
}
