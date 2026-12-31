using IncreasingFund.Domain.Models;

namespace IncreasingFund.Application.Abstractions;

public interface IMarketDataSource
{
    string Name { get; }

    Task<IReadOnlyList<PricePoint>> GetDailySeriesAsync(
        MarketDataRequest request,
        CancellationToken cancellationToken = default);
}
