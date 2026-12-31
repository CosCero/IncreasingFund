using IncreasingFund.Business;

var outputPath = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "site", "data.js"));

using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
var client = new TencentMarketClient(httpClient);
var previous = await DashboardStore.ReadAsync(outputPath);
var previousByKey = previous?.Markets.ToDictionary(market => market.Key) ?? [];
var snapshots = new List<MarketSnapshot>();

foreach (var definition in MarketDefinitions.All)
{
    try
    {
        var indexTask = client.GetDailySeriesAsync(definition.QuoteCode, definition.Market);
        var etfTask = definition.QuoteCode == definition.EtfCode
            ? indexTask
            : client.GetDailySeriesAsync(definition.EtfCode, "cn");
        await Task.WhenAll(indexTask, etfTask);
        snapshots.Add(MarketCalculator.CreateSnapshot(definition, indexTask.Result, etfTask.Result));
        Console.WriteLine($"Updated {definition.Name}");
    }
    catch (Exception exception) when (previousByKey.TryGetValue(definition.Key, out var fallback))
    {
        snapshots.Add(fallback);
        Console.Error.WriteLine($"Retained {definition.Name}: {exception.Message}");
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"Skipped {definition.Name}: {exception.Message}");
    }
}

if (snapshots.Count == 0)
{
    throw new InvalidOperationException("No market data could be fetched and no previous data is available.");
}

var dashboard = new MarketDashboard(
    DateTimeOffset.UtcNow,
    "腾讯行情日K（非实时）",
    snapshots);
await DashboardStore.WriteAsync(outputPath, dashboard);
Console.WriteLine($"Wrote {snapshots.Count} markets to {outputPath}");
