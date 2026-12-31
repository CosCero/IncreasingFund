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
				cancellationToken.ThrowIfCancellationRequested();
				try
				{
					var series = await source.GetDailySeriesAsync(request, cancellationToken);
					if (series.Count < Math.Max(2, request.MinimumCount))
					{
						throw new InvalidDataException($"{source.Name} 仅返回 {series.Count} 条数据。");
					}
					if (series[^1].Date < request.MinimumLatestDate)
					{
						throw new InvalidDataException($"{source.Name} 行情日期回退至 {series[^1].Date:yyyy-MM-dd}。");
					}
					for (var i = 0; i < series.Count; i++)
					{
						if (series[i].Close <= 0 || (i > 0 && series[i].Date <= series[i - 1].Date))
						{
							throw new InvalidDataException($"{source.Name} 行情价格或日期异常：{series[i].Date}");
						}
					}

					return new MarketDataResult(source.Name, series);
				}
				// HttpClient timeouts can also throw TaskCanceledException.
				catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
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
