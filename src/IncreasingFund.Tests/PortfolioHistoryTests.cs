using IncreasingFund.Application.Services;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class PortfolioHistoryTests
{
	[TestMethod]
	public void AlignUsesOnlySharedDatesAndKeepsBothDividendSeries()
	{
		var start = new DateOnly(2024, 1, 2);
		PricePoint[] prices = [new(start.AddDays(2), 3), new(start, 1), new(start.AddDays(1), 2)];
		PricePoint[] totals = [new(start, 10), new(start.AddDays(2), 30)];
		var days = PortfolioHistory.Align(prices, prices, prices, prices, prices, totals);

		Assert.HasCount(2, days);
		Assert.AreEqual(start, days[0].Date);
		Assert.AreEqual(3m, days[1].Dividend);
		Assert.AreEqual(30m, days[1].DividendTotal);
	}

	[TestMethod]
	public void AlignRejectsIncompleteOrInvalidHistory()
	{
		PricePoint[] prices = [new(new DateOnly(2024, 1, 2), 1), new(new DateOnly(2024, 1, 3), 2)];
		Assert.ThrowsExactly<InvalidDataException>(() =>
			PortfolioHistory.Align(prices, prices, prices, prices[..1], prices, prices));
		Assert.ThrowsExactly<InvalidDataException>(() =>
			PortfolioHistory.Align(prices, prices, [prices[0], prices[1] with { Close = 0 }], prices, prices, prices));
		Assert.ThrowsExactly<InvalidDataException>(() =>
			PortfolioHistory.Align(prices, prices, [.. prices, prices[0]], prices, prices, prices));
	}

	[TestMethod]
	public void NewDatesCannotMaskMissingHistoricalDates()
	{
		var start = new DateOnly(2024, 1, 2);
		PortfolioDay Day(int offset) => new(start.AddDays(offset), 1, 1, 1, 1, 1, 1);
		PortfolioDay[] previous = [Day(0), Day(1), Day(2)];
		PortfolioHistory.ValidateCoverage([.. previous, Day(3)], previous, start);
		Assert.ThrowsExactly<InvalidDataException>(() =>
			PortfolioHistory.ValidateCoverage([Day(0), Day(2), Day(3)], previous, start));
		Assert.ThrowsExactly<InvalidDataException>(() =>
			PortfolioHistory.ValidateCoverage([Day(1), Day(2)], [], start));
	}
}
