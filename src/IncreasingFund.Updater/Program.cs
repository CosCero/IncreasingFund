using IncreasingFund.Application.Services;
using IncreasingFund.Domain.Models;
using IncreasingFund.Infrastructure.MarketData;
using IncreasingFund.Infrastructure.Persistence;
using IncreasingFund.Updater.Configuration;

var outputPath = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "src", "IncreasingFund.Web", "data.js"));

using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
var client = new FallbackMarketDataClient(
[
    new TencentMarketDataSource(httpClient),
    new EastMoneyMarketDataSource(httpClient)
]);
var previous = await DashboardStore.ReadAsync(outputPath);
var previousByKey = previous?.Markets.ToDictionary(market => market.Key) ?? [];
var snapshots = new List<MarketSnapshot>();

foreach (var definition in MarketDefinitions.All)
{
    try
    {
        var indexRequest = new MarketDataRequest(
            definition.Market,
            definition.QuoteTencentCode,
            definition.QuoteEastMoneyCode);
        var etfRequest = new MarketDataRequest(
            "cn",
            definition.EtfTencentCode,
            definition.EtfEastMoneyCode);
        var indexTask = client.GetDailySeriesAsync(indexRequest);
        var etfTask = definition.QuoteTencentCode == definition.EtfTencentCode
            ? indexTask
            : client.GetDailySeriesAsync(etfRequest);
        await Task.WhenAll(indexTask, etfTask);
        var source = indexTask.Result.Source == etfTask.Result.Source
            ? indexTask.Result.Source
            : $"指数: {indexTask.Result.Source} / ETF: {etfTask.Result.Source}";
        snapshots.Add(MarketCalculator.CreateSnapshot(
            definition,
            indexTask.Result.Series,
            etfTask.Result.Series,
            source));
        Console.WriteLine($"Updated {definition.Name} via {source}");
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
    "腾讯行情 → 东方财富 → 上次成功快照（日K，非实时）",
    snapshots);
await DashboardStore.WriteAsync(outputPath, dashboard);
Console.WriteLine($"Wrote {snapshots.Count} markets to {outputPath}");
