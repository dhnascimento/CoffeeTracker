using CoffeeTracker.Core.Models;

namespace CoffeeTracker.Core.Interfaces;

public interface IFetchRunRepository
{
    Task<int> CreateAsync(FetchRun run);
    Task UpdateCompletionAsync(int id, int successCount, int failureCount, string? errorDetails);
    Task<IEnumerable<FetchRun>> GetRecentAsync(int count = 10);
}
