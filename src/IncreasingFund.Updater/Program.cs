using IncreasingFund.Application.Services;
using IncreasingFund.Domain.Models;
using IncreasingFund.Infrastructure.MarketData;
using IncreasingFund.Infrastructure.Persistence;
using IncreasingFund.Updater.Configuration;
using System.Text.Json;

if (args is ["--portfolio-exchange" or "--portfolio-otc", var destination])
{
	await RefreshPortfolioAsync(destination, args[0] == "--portfolio-otc");
	return;
}

if (args.Length > 1 || args.Length == 1 && args[0].StartsWith('-'))
{
	Console.Error.WriteLine("Usage: IncreasingFund.Updater [output.js | --portfolio-exchange output.js | --portfolio-otc output.js]");
	Environment.ExitCode = 1;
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
	var prior = previousByKey.GetValueOrDefault(definition.Key);
	try
	{
		var indexRequest = new MarketDataRequest(
			definition.Market,
			definition.QuoteTencentCode,
			definition.QuoteEastMoneyCode,
			MinimumLatestDate: prior?.Date,
			MinimumCount: prior?.Series.Count ?? 2);
		var etfRequest = new MarketDataRequest(
			"cn",
			definition.EtfTencentCode,
			definition.EtfEastMoneyCode,
			MinimumLatestDate: prior?.EtfDate);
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
	catch (AggregateException exception)
	{
		if (prior is not null) snapshots.Add(prior);
		Console.Error.WriteLine($"{(prior is null ? "Skipped" : "Retained")} {definition.Name}: {exception.Message}");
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

static async Task RefreshPortfolioAsync(string path, bool otc)
{
	var name = otc ? "PORTFOLIO_OTC" : "PORTFOLIO_EXCHANGE";
	var prefix = $"window.{name}_DATA=";
	var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
	PortfolioDay[] previous = [];
	if (File.Exists(path))
	{
		var content = await File.ReadAllTextAsync(path);
		var separator = content.IndexOf(';');
		if (!content.StartsWith(prefix, StringComparison.Ordinal) || separator <= prefix.Length
			|| JsonSerializer.Deserialize<PortfolioDay[]>(content.AsSpan(prefix.Length, separator - prefix.Length), json)
				is not { Length: >= 2 } existing)
		{
			throw new InvalidDataException($"无效或类型不匹配的组合快照：{path}");
		}
		previous = existing;
	}
	var start = new DateOnly(2010, 12, 31);
	var end = DateOnly.FromDateTime(DateTime.UtcNow);
	using var http = new HttpClient(new HttpClientHandler
		{ MaxConnectionsPerServer = 2, AutomaticDecompression = System.Net.DecompressionMethods.All })
		{ Timeout = TimeSpan.FromSeconds(120) };
	var east = new EastMoneyMarketDataSource(http);
	var csi = new CsIndexMarketDataSource(http);
	var funds = new FundHistorySource(http);
	Task<IReadOnlyList<PricePoint>> History(string code) => Retry(code, () =>
		code.StartsWith("1.", StringComparison.Ordinal)
			? east.GetAdjustedHistoryAsync(code, start, end)
			: csi.GetDailySeriesAsync(new MarketDataRequest("cn", "", "", code, start, end)));
	Task<FundHistory> Fund(string code) => Retry(code, () => funds.GetAsync(code));
	static async Task<T> Retry<T>(string code, Func<Task<T>> fetch)
	{
		try
		{
			return await fetch();
		}
		catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
		{
			Console.Error.WriteLine($"Retrying {code}: {error.Message}");
			await Task.Delay(500);
			return await fetch();
		}
	}

	PortfolioDay[] days;
	try
	{
		if (otc)
		{
			var series = await Task.WhenAll(Fund("160213"), Fund("007466"), Fund("000218"), Fund("006961"), Fund("000198"));
			days = PortfolioHistory.Align(series[0].Reinvested, series[1].Unit, series[2].Reinvested,
				series[3].Reinvested, series[4].Reinvested, series[1].Reinvested);
		}
		else
		{
			var series = await Task.WhenAll(History("1.513100"), History("H30269"), History("1.518880"),
				History("931080"), History("1.511880"), History("H20269"));
			days = PortfolioHistory.Align(series[0], series[1], series[2], series[3], series[4], series[5]);
		}
		PortfolioHistory.ValidateCoverage(days, previous, otc ? new DateOnly(2019, 7, 15) : new DateOnly(2013, 7, 29));
	}
	catch (Exception error) when (previous.Length > 0 && error is HttpRequestException or TaskCanceledException
		or InvalidDataException or JsonException or KeyNotFoundException or FormatException)
	{
		Console.Error.WriteLine($"Retained portfolio snapshot: {error.Message}");
		return;
	}
	await DashboardStore.WriteScriptAsync(path, prefix + JsonSerializer.Serialize(days, json) +
		$";\nwindow.{name}_UPDATED_AT=\"{DateTimeOffset.UtcNow:O}\";");
	Console.WriteLine($"Portfolio: {days.Length} days, {days[0].Date:yyyy-MM-dd} to {days[^1].Date:yyyy-MM-dd}");
}
