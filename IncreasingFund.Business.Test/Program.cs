using IncreasingFund.Business;

var tests = new (string Name, Func<Task> Run)[]
{
    ("PercentChange rounds percentage", () => RunSync(TestPercentChange)),
    ("Snapshot computes returns and tiers", () => RunSync(TestSnapshot)),
    ("Short history has no period return", () => RunSync(TestShortHistory)),
    ("Dashboard store accepts trailing newline", TestDashboardStore),
    ("Market client falls back to second source", TestSourceFallback),
    ("Market client reports all source failures", TestAllSourcesFail)
};

var failures = 0;
foreach (var test in tests)
{
    try
    {
        await test.Run();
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

    Equal(3, result.BuyTiers.Count);
    True(result.YearReturn is not null, "Expected one-year return.");
    True(result.BuyTiers.All(tier => tier.EtfPrice > 0), "Expected positive ETF reference prices.");
    Equal("测试源", result.DataSource);
}

static async Task TestSourceFallback()
{
    var expected = new[]
    {
        new PricePoint(new DateOnly(2026, 1, 1), 100m),
        new PricePoint(new DateOnly(2026, 1, 2), 101m)
    };
    var primary = new StubMarketDataSource("primary", _ => throw new HttpRequestException("offline"));
    var fallback = new StubMarketDataSource("fallback", _ => expected);
    var client = new FallbackMarketDataClient([primary, fallback]);

    var result = await client.GetDailySeriesAsync(new MarketDataRequest("cn", "test", "test"));

    Equal("fallback", result.Source);
    Equal(2, result.Series.Count);
    Equal(1, primary.CallCount);
    Equal(1, fallback.CallCount);
}

static async Task TestAllSourcesFail()
{
    var first = new StubMarketDataSource("first", _ => throw new HttpRequestException("offline"));
    var second = new StubMarketDataSource("second", _ => Array.Empty<PricePoint>());
    var client = new FallbackMarketDataClient([first, second]);

    try
    {
        await client.GetDailySeriesAsync(new MarketDataRequest("cn", "test", "test"));
        throw new InvalidOperationException("Expected fallback chain to fail.");
    }
    catch (AggregateException exception)
    {
        Equal(2, exception.InnerExceptions.Count);
    }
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

static async Task TestDashboardStore()
{
    var path = Path.Combine(Path.GetTempPath(), $"increasing-fund-{Guid.NewGuid():N}.js");
    try
    {
        await File.WriteAllTextAsync(path, "window.MARKET_DATA={\"updatedAt\":\"2026-12-31T00:00:00+00:00\",\"source\":\"test\",\"markets\":[]};\n");
        var result = await DashboardStore.ReadAsync(path);
        True(result is not null, "Expected dashboard data.");
        Equal("test", result!.Source);
    }
    finally
    {
        File.Delete(path);
    }
}

static Task RunSync(Action action)
{
    action();
    return Task.CompletedTask;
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

file sealed class StubMarketDataSource(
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
