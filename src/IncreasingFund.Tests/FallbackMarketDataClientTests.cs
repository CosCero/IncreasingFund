using IncreasingFund.Application.Abstractions;
using IncreasingFund.Application.Services;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class FallbackMarketDataClientTests
{
	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task GetDailySeriesFallsBackToSecondSource(bool timeout)
	{
		var expected = new[]
		{
			new PricePoint(new DateOnly(2026, 1, 1), 100m),
			new PricePoint(new DateOnly(2026, 1, 2), 101m)
		};
		var primary = new StubMarketDataSource("primary", _ => timeout
			? throw new TaskCanceledException("timeout", new TimeoutException())
			: throw new HttpRequestException("offline"));
		var fallback = new StubMarketDataSource("fallback", _ => expected);
		var client = new FallbackMarketDataClient([primary, fallback]);

		var result = await client.GetDailySeriesAsync(new MarketDataRequest("cn", "test", "test"));

		Assert.AreEqual("fallback", result.Source);
		Assert.HasCount(2, result.Series);
		Assert.AreEqual(2, primary.CallCount);
		Assert.AreEqual(1, fallback.CallCount);
	}

	[TestMethod]
	public async Task FallsBackWhenQuotesHaveDuplicateDatesOrNonPositivePrices()
	{
		var first = new PricePoint(new DateOnly(2024, 1, 2), 100);
		var last = new PricePoint(first.Date.AddDays(1), 101);
		var calls = 0;
		var primary = new StubMarketDataSource("primary", _ =>
			++calls == 1 ? [first, first] : [first, last with { Close = 0 }]);
		var fallback = new StubMarketDataSource("fallback", _ => [first, last]);
		var result = await new FallbackMarketDataClient([primary, fallback])
			.GetDailySeriesAsync(new MarketDataRequest("cn", "test", "test"));
		Assert.AreEqual("fallback", result.Source);
	}

	[TestMethod]
	public async Task RejectsOlderAndTruncatedIndexHistoryBeforeReplacingSnapshot()
	{
		var start = new DateOnly(2024, 1, 2);
		var prices = Enumerable.Range(0, 4).Select(i => new PricePoint(start.AddDays(i), 100 + i)).ToArray();
		var calls = 0;
		var primary = new StubMarketDataSource("primary", _ => ++calls == 1
			? [new PricePoint(start.AddDays(-1), 99), .. prices[..2]] : prices[2..]);
		var fallback = new StubMarketDataSource("fallback", _ => prices[1..]);
		var result = await new FallbackMarketDataClient([primary, fallback])
			.GetDailySeriesAsync(new MarketDataRequest("cn", "test", "test",
				MinimumLatestDate: prices[2].Date, MinimumCount: 3));
		Assert.AreEqual("fallback", result.Source);
		Assert.AreEqual(prices[^1], result.Series[^1]);
	}

	[TestMethod]
	public async Task CallerCancellationStopsRetriesAndFallback()
	{
		using var cancellation = new CancellationTokenSource();
		var primary = new StubMarketDataSource("primary", _ =>
		{
			cancellation.Cancel();
			throw new OperationCanceledException(cancellation.Token);
		});
		var fallback = new StubMarketDataSource("fallback", _ => []);
		var client = new FallbackMarketDataClient([primary, fallback]);

		await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
			client.GetDailySeriesAsync(new MarketDataRequest("cn", "test", "test"), cancellation.Token));
		Assert.AreEqual(1, primary.CallCount);
		Assert.AreEqual(0, fallback.CallCount);
	}

	[TestMethod]
	public async Task GetDailySeriesReportsAllSourceFailures()
	{
		var first = new StubMarketDataSource("first", _ => throw new HttpRequestException("offline"));
		var second = new StubMarketDataSource("second", _ => Array.Empty<PricePoint>());
		var client = new FallbackMarketDataClient([first, second]);

		var exception = await Assert.ThrowsExactlyAsync<AggregateException>(
			() => client.GetDailySeriesAsync(new MarketDataRequest("cn", "test", "test")));

		Assert.HasCount(4, exception.InnerExceptions);
	}

	private sealed class StubMarketDataSource(
		string name,
		Func<MarketDataRequest, IReadOnlyList<PricePoint>> handler) : IMarketDataSource
	{
		public string Name => name;

		public int CallCount { get; private set; }

		public Task<IReadOnlyList<PricePoint>> GetDailySeriesAsync(
			MarketDataRequest request,
			CancellationToken cancellationToken = default)
		{
			CallCount++;
			return Task.FromResult(handler(request));
		}
	}
}
