using CoffeeTracker.Core.Interfaces;
using CoffeeTracker.Core.Models;
using Dapper;

namespace CoffeeTracker.Data.Repositories;

public class PriceSnapshotRepository : IPriceSnapshotRepository
{
    private readonly DbConnectionFactory _dbFactory;

    public PriceSnapshotRepository(DbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task InsertAsync(PriceSnapshot snapshot)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO PriceSnapshots (ProductId, PriceCAD, WeightGrams, PricePer100g, VariantInfo, FetchedAt)
            VALUES (@ProductId, @PriceCAD, @WeightGrams, @PricePer100g, @VariantInfo, @FetchedAt)";

        await connection.ExecuteAsync(sql, new
        {
            snapshot.ProductId,
            snapshot.PriceCAD,
            snapshot.WeightGrams,
            snapshot.PricePer100g,
            snapshot.VariantInfo,
            FetchedAt = DateTime.UtcNow.ToString("o")
        });
    }

    public async Task<PriceSnapshot?> GetLatestAsync(int productId)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<PriceSnapshot>(@"
            SELECT * FROM PriceSnapshots
            WHERE ProductId = @ProductId
            ORDER BY FetchedAt DESC LIMIT 1",
            new { ProductId = productId });
    }

    public async Task<IEnumerable<PriceSnapshot>> GetHistoryAsync(int productId)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryAsync<PriceSnapshot>(@"
            SELECT * FROM PriceSnapshots
            WHERE ProductId = @ProductId
            ORDER BY FetchedAt ASC",
            new { ProductId = productId });
    }
}
