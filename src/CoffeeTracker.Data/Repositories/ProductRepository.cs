using CoffeeTracker.Core.Interfaces;
using CoffeeTracker.Core.Models;
using Dapper;

namespace CoffeeTracker.Data.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly DbConnectionFactory _dbFactory;

    public ProductRepository(DbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<int> UpsertAsync(int roasterId, NormalizedProduct product)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO Products (RoasterId, ExternalId, Name, ProductUrl, IsAvailable, FirstSeenAt, LastSeenAt)
            VALUES (@RoasterId, @ExternalId, @Name, @ProductUrl, 1, datetime('now'), datetime('now'))
            ON CONFLICT(RoasterId, ExternalId) DO UPDATE SET
                Name = excluded.Name,
                ProductUrl = excluded.ProductUrl,
                IsAvailable = 1,
                LastSeenAt = datetime('now')
            RETURNING Id";

        return await connection.ExecuteScalarAsync<int>(sql, new
        {
            RoasterId = roasterId,
            product.ExternalId,
            product.Name,
            product.ProductUrl
        });
    }

    public async Task<IEnumerable<Product>> GetByRoasterAsync(int roasterId)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryAsync<Product>(
            "SELECT * FROM Products WHERE RoasterId = @RoasterId",
            new { RoasterId = roasterId });
    }

    public async Task MarkUnavailableAsync(int roasterId, IEnumerable<string> activeExternalIds)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        var ids = activeExternalIds.ToList();
        if (ids.Count == 0)
        {
            await connection.ExecuteAsync(
                "UPDATE Products SET IsAvailable = 0 WHERE RoasterId = @RoasterId",
                new { RoasterId = roasterId });
            return;
        }

        await connection.ExecuteAsync(@"
            UPDATE Products SET IsAvailable = 0
            WHERE RoasterId = @RoasterId
            AND ExternalId NOT IN @ActiveIds",
            new { RoasterId = roasterId, ActiveIds = ids });
    }
}
