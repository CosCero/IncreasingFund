using IncreasingFund.Application.Services;
using IncreasingFund.Domain.Models;
using IncreasingFund.Infrastructure.MarketData;
using IncreasingFund.Infrastructure.Persistence;
using IncreasingFund.Updater.Configuration;
using System.Text.Json;

if (args is ["--portfolio", var destination])
{
	await RefreshPortfolioAsync(destination);
	return;
}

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
var refreshedCount = 0;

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
		refreshedCount++;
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

if (refreshedCount == 0)
{
	Console.Error.WriteLine("No markets refreshed. Keeping the previous snapshot and timestamp unchanged.");
	return;
}

var dashboard = new MarketDashboard(
	DateTimeOffset.UtcNow,
	"腾讯行情 → 东方财富 → 上次成功快照（日K，非实时）",
	snapshots);
await DashboardStore.WriteAsync(outputPath, dashboard);
Console.WriteLine($"Wrote {snapshots.Count} markets to {outputPath}");

static async Task RefreshPortfolioAsync(string path)
{
	const string prefix = "window.PORTFOLIO_DATA=";
	var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
	var start = new DateOnly(2010, 12, 31);
	var end = DateOnly.FromDateTime(DateTime.UtcNow);
	using var http = new HttpClient(new HttpClientHandler { MaxConnectionsPerServer = 2 })
		{ Timeout = TimeSpan.FromSeconds(120) };
	var east = new EastMoneyMarketDataSource(http);
	var csi = new CsIndexMarketDataSource(http);
	async Task<IReadOnlyList<PricePoint>> History(string code)
	{
		Task<IReadOnlyList<PricePoint>> Fetch() => code.StartsWith("1.", StringComparison.Ordinal)
			? east.GetAdjustedHistoryAsync(code, start, end)
			: csi.GetDailySeriesAsync(new MarketDataRequest("cn", "", "", code, start, end));
		try
		{
			return await Fetch();
		}
		catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
		{
			Console.Error.WriteLine($"Retrying {code}: {error.Message}");
			await Task.Delay(500);
			return await Fetch();
		}
	}

	PortfolioDay[] days;
	try
	{
		var series = await Task.WhenAll(History("1.513100"), History("H30269"), History("1.518880"),
			History("931080"), History("1.511880"), History("H20269"));
		days = PortfolioHistory.Align(series[0], series[1], series[2], series[3], series[4], series[5]);
		if (days[0].Date.Year > 2013 || days.Zip(days.Skip(1)).Any(pair =>
			pair.Second.Date.DayNumber - pair.First.Date.DayNumber > 20))
		{
			throw new InvalidDataException("组合历史被截断或存在过长断档。");
		}
		if (File.Exists(path))
		{
			var content = await File.ReadAllTextAsync(path);
			var old = JsonSerializer.Deserialize<PortfolioDay[]>(content[prefix.Length..].TrimEnd(';'), json)!;
			if (days[0].Date > old[0].Date || days[^1].Date < old[^1].Date || days.Length < old.Length)
			{
				throw new InvalidDataException("组合历史覆盖范围缩短。");
			}
		}
	}
	catch (Exception error) when (File.Exists(path) && error is HttpRequestException or TaskCanceledException
		or InvalidDataException or JsonException or KeyNotFoundException or FormatException)
	{
		Console.Error.WriteLine($"Retained portfolio snapshot: {error.Message}");
		return;
	}
	await File.WriteAllTextAsync(path, prefix + JsonSerializer.Serialize(days, json) + ";");
	Console.WriteLine($"Portfolio: {days.Length} days, {days[0].Date:yyyy-MM-dd} to {days[^1].Date:yyyy-MM-dd}");
}
