using CoffeeTracker.Core.Interfaces;
using CoffeeTracker.Core.Models;
using Dapper;

namespace CoffeeTracker.Data.Repositories;

public class RoasterRepository : IRoasterRepository
{
    private readonly DbConnectionFactory _dbFactory;

    public RoasterRepository(DbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Roaster?> GetBySlugAsync(string slug)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<Roaster>(
            "SELECT * FROM Roasters WHERE Slug = @Slug",
            new { Slug = slug });
    }

    public async Task<IEnumerable<Roaster>> GetAllActiveAsync()
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryAsync<Roaster>(
            "SELECT * FROM Roasters WHERE IsActive = 1");
    }

    public async Task<int> UpsertAsync(RoasterConfig config)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        const string sql = @"
            INSERT INTO Roasters (Name, Slug, Domain, AdapterType)
            VALUES (@Name, @Slug, @Domain, @AdapterType)
            ON CONFLICT(Slug) DO UPDATE SET
                Name = excluded.Name,
                Domain = excluded.Domain,
                AdapterType = excluded.AdapterType
            RETURNING Id";

        return await connection.ExecuteScalarAsync<int>(sql, new
        {
            config.Name,
            config.Slug,
            config.Domain,
            config.AdapterType
        });
    }
}
