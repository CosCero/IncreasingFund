using IncreasingFund.Business;

var tests = new (string Name, Action Run)[]
{
    ("PercentChange rounds percentage", TestPercentChange),
    ("Snapshot computes returns and tiers", TestSnapshot),
    ("Short history has no period return", TestShortHistory)
};

var failures = 0;
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception exception)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {test.Name}: {exception.Message}");
    }
}

return failures;

static void TestPercentChange()
{
    Equal(12.35m, MarketCalculator.PercentChange(100m, 112.345m));
}

static void TestSnapshot()
{
    var definition = new MarketDefinition(
        "test", "测试指数", "TEST", "测试", "cn", "sh000001", "sh510000", "测试ETF");
    var start = new DateOnly(2025, 1, 1);
    var indexSeries = Enumerable.Range(0, 300)
        .Select(day => new PricePoint(start.AddDays(day), 100m + day))
        .ToArray();
    var etfSeries = Enumerable.Range(0, 300)
        .Select(day => new PricePoint(start.AddDays(day), 1m + day / 100m))
        .ToArray();

    var result = MarketCalculator.CreateSnapshot(definition, indexSeries, etfSeries);

    Equal(3, result.BuyTiers.Count);
    True(result.YearReturn is not null, "Expected one-year return.");
    True(result.BuyTiers.All(tier => tier.EtfPrice > 0), "Expected positive ETF reference prices.");
}

static void TestShortHistory()
{
    var series = new[]
    {
        new PricePoint(new DateOnly(2026, 1, 1), 100m),
        new PricePoint(new DateOnly(2026, 1, 2), 101m)
    };

    True(MarketCalculator.PeriodReturn(series, 22) is null, "Expected no return for short history.");
}

static void Equal<T>(T expected, T actual) where T : notnull
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"Expected {expected}, actual {actual}.");
    }
}

static void True(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
