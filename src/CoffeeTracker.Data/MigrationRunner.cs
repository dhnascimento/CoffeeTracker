using Dapper;

namespace CoffeeTracker.Data;

public class MigrationRunner
{
    private readonly DbConnectionFactory _dbFactory;

    public MigrationRunner(DbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task ApplyMigrationsAsync()
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("PRAGMA journal_mode=WAL;");

        await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS _Migrations (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE,
                AppliedAt TEXT NOT NULL DEFAULT (datetime('now'))
            )");

        var applied = (await connection.QueryAsync<string>("SELECT Name FROM _Migrations"))
            .ToHashSet();

        foreach (var migration in GetMigrations())
        {
            if (applied.Contains(migration.Name))
                continue;

            using var transaction = connection.BeginTransaction();
            await connection.ExecuteAsync(migration.Sql, transaction: transaction);
            await connection.ExecuteAsync(
                "INSERT INTO _Migrations (Name) VALUES (@Name)",
                new { migration.Name },
                transaction: transaction);
            transaction.Commit();
        }
    }

    private static IEnumerable<(string Name, string Sql)> GetMigrations()
    {
        yield return ("001_initial_schema", GetEmbeddedMigration());
    }

    private static string GetEmbeddedMigration()
    {
        var assembly = typeof(MigrationRunner).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("migrations.sql"))
            ?? throw new InvalidOperationException("Could not find embedded migrations.sql resource.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
