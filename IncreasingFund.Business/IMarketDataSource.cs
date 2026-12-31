namespace IncreasingFund.Business;

public interface IMarketDataSource
{
    string Name { get; }

    Task<IReadOnlyList<PricePoint>> GetDailySeriesAsync(
        MarketDataRequest request,
        CancellationToken cancellationToken = default);
}
