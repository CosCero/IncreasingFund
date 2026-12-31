using IncreasingFund.Application.Services;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class MarketCalculatorTests
{
    [TestMethod]
    public void PercentChangeRoundsPercentage()
    {
        Assert.AreEqual(12.35m, MarketCalculator.PercentChange(100m, 112.345m));
    }

    [TestMethod]
    public void CreateSnapshotComputesReturnsAndTiers()
    {
        var definition = new MarketDefinition(
            "test", "测试指数", "TEST", "测试", "cn",
            "sh000001", "1.000001", "sh510000", "1.510000", "测试ETF");
        var start = new DateOnly(2025, 1, 1);
        var indexSeries = Enumerable.Range(0, 300)
            .Select(day => new PricePoint(start.AddDays(day), 100m + day))
            .ToArray();
        var etfSeries = Enumerable.Range(0, 300)
            .Select(day => new PricePoint(start.AddDays(day), 1m + day / 100m))
            .ToArray();

        var result = MarketCalculator.CreateSnapshot(definition, indexSeries, etfSeries, "测试源");

        Assert.HasCount(3, result.BuyTiers);
        Assert.IsNotNull(result.YearReturn);
        Assert.IsTrue(result.BuyTiers.All(tier => tier.EtfPrice > 0));
        Assert.AreEqual("测试源", result.DataSource);
    }

    [TestMethod]
    public void PeriodReturnReturnsNullForShortHistory()
    {
        var series = new[]
        {
            new PricePoint(new DateOnly(2026, 1, 1), 100m),
            new PricePoint(new DateOnly(2026, 1, 2), 101m)
        };

        Assert.IsNull(MarketCalculator.PeriodReturn(series, 22));
    }
}
