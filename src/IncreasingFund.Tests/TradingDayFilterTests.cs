using IncreasingFund.Domain.Models;
using IncreasingFund.Infrastructure.MarketData;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class TradingDayFilterTests
{
	[TestMethod]
	[DataRow(7, 59, 1)]
	[DataRow(8, 0, 2)]
	public void FutureQuotesCannotMaskIncompleteTradingDay(int hour, int minute, int expected)
	{
		var now = new DateTimeOffset(2024, 1, 3, hour, minute, 0, TimeSpan.Zero);
		var today = new DateOnly(2024, 1, 3);
		List<PricePoint> points = [new(today.AddDays(-1), 1), new(today, 2), new(today.AddDays(1), 3)];
		TradingDayFilter.RemoveIncompleteDay(points, "cn", now);
		Assert.HasCount(expected, points);
		Assert.AreEqual(today.AddDays(expected - 2), points[^1].Date);
	}
}
