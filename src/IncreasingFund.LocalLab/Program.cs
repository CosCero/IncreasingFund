using System.Text.RegularExpressions;
using IncreasingFund.Application.Abstractions;
using IncreasingFund.Domain.Models;
using IncreasingFund.Infrastructure.MarketData;

if (args is ["--rotation"])
{
	await RotationBacktest.RunAsync();
	return;
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:5188");
builder.Services.AddHttpClient("market", client => client.Timeout = TimeSpan.FromSeconds(30));
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/probe", async (
	string code,
	string? market,
	string? start,
	string? tencentCode,
	string? eastMoneyCode,
	string? csIndexCode,
	IHttpClientFactory factory,
	CancellationToken cancellationToken) =>
{
	if (!CodeResolver.IsSafeCode(code) || new[] { tencentCode, eastMoneyCode, csIndexCode }
		.Any(value => !string.IsNullOrWhiteSpace(value) && !CodeResolver.IsSafeCode(value)))
	{
		return Results.BadRequest(new { error = "代码只能包含字母、数字、点、下划线和连字符。" });
	}

	var resolved = CodeResolver.Resolve(code, market ?? "cn");
	var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-5));
	if (!string.IsNullOrEmpty(start) && !DateOnly.TryParseExact(start, "yyyy-MM-dd", out startDate))
	{
		return Results.BadRequest(new { error = "开始日期格式应为 yyyy-MM-dd。" });
	}
	var request = new MarketDataRequest(
		resolved.Market,
		string.IsNullOrWhiteSpace(tencentCode) ? resolved.Tencent : tencentCode,
		string.IsNullOrWhiteSpace(eastMoneyCode) ? resolved.EastMoney : eastMoneyCode,
		string.IsNullOrWhiteSpace(csIndexCode) ? resolved.CsIndex : csIndexCode,
		startDate,
		DateOnly.FromDateTime(DateTime.UtcNow));
	var client = factory.CreateClient("market");
	IMarketDataSource[] sources =
	[
		new TencentMarketDataSource(client),
		new EastMoneyMarketDataSource(client),
		new CsIndexMarketDataSource(client)
	];
	var probes = await Task.WhenAll(sources.Select(source => ProbeAsync(source, request, cancellationToken)));
	return Results.Ok(new
	{
		code = code.ToUpperInvariant(),
		resolved = new { request.Market, request.TencentCode, request.EastMoneyCode, request.CsIndexCode },
		probes
	});
});

app.Run();

static async Task<object> ProbeAsync(
	IMarketDataSource source,
	MarketDataRequest request,
	CancellationToken cancellationToken)
{
	var started = DateTimeOffset.UtcNow;
	try
	{
		var series = await source.GetDailySeriesAsync(request, cancellationToken);
		var filtered = series.Where(point => point.Date >= request.StartDate).ToArray();
		return new
		{
			source = source.Name,
			success = filtered.Length >= 2,
			error = filtered.Length < 2 ? "所选区间不足两个交易日。" : null,
			skipped = false,
			elapsedMs = (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds,
			count = filtered.Length,
			firstDate = filtered.FirstOrDefault()?.Date,
			lastDate = filtered.LastOrDefault()?.Date,
			lastClose = filtered.LastOrDefault()?.Close,
			series = filtered
		};
	}
	catch (NotSupportedException exception)
	{
		return new
		{
			source = source.Name,
			success = false,
			skipped = true,
			elapsedMs = (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds,
			error = exception.Message
		};
	}
	catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
	{
		return new
		{
			source = source.Name,
			success = false,
			skipped = false,
			elapsedMs = (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds,
			error = exception.GetBaseException().Message
		};
	}
}

internal static partial class CodeResolver
{
	[GeneratedRegex("^[A-Za-z0-9._-]{1,32}$", RegexOptions.CultureInvariant)]
	private static partial Regex SafeCodeRegex();

	public static bool IsSafeCode(string? value) => value is not null && SafeCodeRegex().IsMatch(value);

	public static ResolvedCode Resolve(string rawCode, string rawMarket)
	{
		var code = rawCode.Trim().ToUpperInvariant();
		var market = rawMarket.Trim().ToLowerInvariant();
		if (market == "cn" && code.StartsWith('H') && code.Length > 1)
		{
			return new ResolvedCode("cn", $"cs{code}", $"2.{code}", code);
		}

		if (market == "cn" && code.Length == 6 && code.All(char.IsAsciiDigit))
		{
			var isSh = code.StartsWith("000", StringComparison.Ordinal)
				|| code.StartsWith('5')
				|| code.StartsWith('6')
				|| code.StartsWith('9');
			return new ResolvedCode("cn", $"{(isSh ? "sh" : "sz")}{code}", $"{(isSh ? "1" : "0")}.{code}", null);
		}

		return market switch
		{
			"hk" => new ResolvedCode("hk", $"hk{code}", $"100.{code}", null),
			"us" => new ResolvedCode("us", $"us{code}", $"100.{code}", null),
			_ => new ResolvedCode("cn", code.ToLowerInvariant(), code, null)
		};
	}
}

internal sealed record ResolvedCode(string Market, string Tencent, string EastMoney, string? CsIndex);
