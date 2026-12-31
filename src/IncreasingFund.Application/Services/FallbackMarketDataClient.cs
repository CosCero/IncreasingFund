using IncreasingFund.Application.Abstractions;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Application.Services;

public sealed class FallbackMarketDataClient(IEnumerable<IMarketDataSource> sources)
{
    private readonly IReadOnlyList<IMarketDataSource> sources = sources.ToArray();

    public async Task<MarketDataResult> GetDailySeriesAsync(
        MarketDataRequest request,
        CancellationToken cancellationToken = default)
    {
        var failures = new List<Exception>();
        foreach (var source in sources)
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                try
                {
                    var series = await source.GetDailySeriesAsync(request, cancellationToken);
                    if (series.Count < 2)
                    {
                        throw new InvalidDataException($"{source.Name} 仅返回 {series.Count} 条数据。");
                    }

                    return new MarketDataResult(source.Name, series);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    failures.Add(new InvalidOperationException(
                        $"{source.Name} 第 {attempt} 次: {exception.Message}",
                        exception));
                    if (attempt == 1)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
                    }
                }
            }
        }

        throw new AggregateException(
            $"所有行情源均无法返回 {request.TencentCode}。",
            failures);
    }
}
