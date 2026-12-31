using IncreasingFund.Domain.Models;

namespace IncreasingFund.Application.Services;

public sealed record PortfolioDay(DateOnly Date, decimal Nasdaq, decimal Dividend, decimal Gold,
	decimal LongBond, decimal Cash, decimal DividendTotal);

public static class PortfolioHistory
{
	public static PortfolioDay[] Align(IReadOnlyList<PricePoint> nasdaq, IReadOnlyList<PricePoint> dividend,
		IReadOnlyList<PricePoint> gold, IReadOnlyList<PricePoint> longBond, IReadOnlyList<PricePoint> cash,
		IReadOnlyList<PricePoint> dividendTotal)
	{
		IReadOnlyList<PricePoint>[] series = [nasdaq, dividend, gold, longBond, cash, dividendTotal];
		var prices = series.Select(points => points.ToDictionary(p => p.Date, p => p.Close)).ToArray();
		var days = prices[0].Keys.Where(date => prices.All(map => map.ContainsKey(date))).Order()
			.Select(date => new PortfolioDay(date, prices[0][date], prices[1][date], prices[2][date],
				prices[3][date], prices[4][date], prices[5][date])).ToArray();
		if (days.Length < 2 || series.Any(points => points.Any(point => point.Close <= 0)))
		{
			throw new InvalidDataException("组合历史缺少共同交易日或含非正价格。");
		}
		return days;
	}
}
