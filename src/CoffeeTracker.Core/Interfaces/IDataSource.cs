using CoffeeTracker.Core.Models;

namespace CoffeeTracker.Core.Interfaces;

public interface IDataSource
{
    Task<IEnumerable<RawProduct>> FetchProductsAsync(RoasterConfig config);
}
