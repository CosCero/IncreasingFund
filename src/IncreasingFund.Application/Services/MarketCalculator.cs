using IncreasingFund.Domain.Models;

namespace IncreasingFund.Application.Services;

public static class MarketCalculator
{
	private static readonly (decimal Percentile, string Label)[] TierDefinitions =
	[
		(0.30m, "近5年30%分位"),
		(0.15m, "近5年15%分位"),
		(0.05m, "近5年5%分位")
	];

	public static MarketSnapshot CreateSnapshot(
		MarketDefinition definition,
		IReadOnlyList<PricePoint> indexSeries,
		IReadOnlyList<PricePoint> etfSeries,
		string dataSource)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(indexSeries.Count, 2);
		ArgumentOutOfRangeException.ThrowIfLessThan(etfSeries.Count, 1);

		var latest = indexSeries[^1];
		var previous = indexSeries[^2];
		var etfPrice = etfSeries[^1].Close;
		var history = indexSeries.TakeLast(1250).ToArray();

		return new MarketSnapshot(
			definition.Key,
			definition.Name,
			definition.Symbol,
			definition.Region,
			definition.Market,
			latest.Close,
			latest.Date,
			PercentChange(previous.Close, latest.Close),
			PeriodReturn(indexSeries, 22),
			PeriodReturn(indexSeries, 126),
			PeriodReturn(indexSeries, 252),
			definition.EtfTencentCode[2..],
			definition.EtfName,
			etfPrice,
			dataSource,
			CreateBuyTiers(history, latest.Close, etfPrice),
			history,
			etfSeries[^1].Date);
	}

	public static decimal? PeriodReturn(IReadOnlyList<PricePoint> series, int tradingDays)
	{
		if (series.Count <= tradingDays)
		{
			return null;
		}

		return PercentChange(series[^(tradingDays + 1)].Close, series[^1].Close);
	}

	public static decimal PercentChange(decimal start, decimal end) =>
		start == 0 ? 0 : Math.Round((end / start - 1) * 100, 2, MidpointRounding.AwayFromZero);

	private static IReadOnlyList<BuyTier> CreateBuyTiers(
		IReadOnlyList<PricePoint> series,
		decimal currentIndex,
		decimal currentEtf)
	{
		var sorted = series.Select(point => point.Close).Order().ToArray();
		return TierDefinitions.Select(definition =>
		{
			var index = Math.Clamp((int)(sorted.Length * definition.Percentile), 0, sorted.Length - 1);
			var level = sorted[index];
			var etfReference = currentIndex == 0 ? 0 : currentEtf * level / currentIndex;
			return new BuyTier(
				definition.Label,
				Math.Round(level, 2, MidpointRounding.AwayFromZero),
				Math.Round(etfReference, 3, MidpointRounding.AwayFromZero),
				PercentChange(currentIndex, level));
		}).ToArray();
	}
}
