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
		var prices = series.Select(IndexPrices).ToArray();
		var days = prices[0].Keys.Where(date => prices.All(map => map.ContainsKey(date))).Order()
			.Select(date => new PortfolioDay(date, prices[0][date], prices[1][date], prices[2][date],
				prices[3][date], prices[4][date], prices[5][date])).ToArray();
		if (days.Length < 2)
		{
			throw new InvalidDataException("组合历史缺少共同交易日。");
		}
		return days;
	}

	private static Dictionary<DateOnly, decimal> IndexPrices(IReadOnlyList<PricePoint> points)
	{
		var prices = new Dictionary<DateOnly, decimal>(points.Count);
		foreach (var point in points)
		{
			if (point.Close <= 0 || !prices.TryAdd(point.Date, point.Close))
			{
				throw new InvalidDataException($"组合历史含非正价格或重复日期：{point.Date:yyyy-MM-dd}");
			}
		}
		return prices;
	}

	public static void ValidateCoverage(PortfolioDay[] days, PortfolioDay[] previous, DateOnly expectedStart)
	{
		if (days.Length < 2 || days[0].Date > expectedStart || days.Zip(days.Skip(1)).Any(pair =>
			pair.Second.Date.DayNumber - pair.First.Date.DayNumber > 20))
		{
			throw new InvalidDataException("组合历史被截断或存在过长断档。");
		}
		foreach (var missing in previous.Select(day => day.Date).Except(days.Select(day => day.Date)))
		{
			throw new InvalidDataException($"组合历史缺少原有交易日：{missing:yyyy-MM-dd}");
		}
	}
}
