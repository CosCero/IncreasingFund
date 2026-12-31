using System.Globalization;
using System.Text.Json;
using IncreasingFund.Application.Abstractions;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Infrastructure.MarketData;

public sealed class CsIndexMarketDataSource(HttpClient httpClient) : IMarketDataSource
{
	public string Name => "中证指数官网";

	public async Task<IReadOnlyList<PricePoint>> GetDailySeriesAsync(
		MarketDataRequest request,
		CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrWhiteSpace(request.CsIndexCode))
		{
			throw new NotSupportedException("未提供中证指数代码。");
		}

		var start = request.StartDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-5));
		var end = request.EndDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
		var url = "https://www.csindex.com.cn/csindex-home/perf/index-perf"
			+ $"?indexCode={Uri.EscapeDataString(request.CsIndexCode)}"
			+ $"&startDate={start:yyyyMMdd}&endDate={end:yyyyMMdd}";

		using var message = new HttpRequestMessage(HttpMethod.Get, url);
		message.Headers.UserAgent.ParseAdd("Mozilla/5.0 IncreasingFund/1.0");
		message.Headers.Referrer = new Uri("https://www.csindex.com.cn/");
		using var response = await httpClient.SendAsync(message, cancellationToken);
		response.EnsureSuccessStatusCode();
		await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
		using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
		if (document.RootElement.ValueKind != JsonValueKind.Object
			|| !document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
		{
			throw new InvalidDataException($"中证官网未返回 {request.CsIndexCode} 的日线数组。");
		}

		var prices = new Dictionary<DateOnly, decimal>();
		foreach (var item in data.EnumerateArray())
		{
			if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("tradeDate", out var dateElement)
				|| dateElement.ValueKind != JsonValueKind.String || !item.TryGetProperty("close", out var closeElement))
			{
				throw new InvalidDataException($"中证指数 {request.CsIndexCode} 日线格式异常。");
			}
			if (closeElement.ValueKind == JsonValueKind.Null) continue;
			var rawDate = dateElement.GetString()?.Replace("-", string.Empty, StringComparison.Ordinal);
			if (!DateOnly.TryParseExact(rawDate, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
				|| !TryReadClose(closeElement, out var close) || close <= 0
				|| (!prices.TryAdd(date, close) && prices[date] != close))
			{
				throw new InvalidDataException($"中证指数 {request.CsIndexCode} 日期或收盘价异常：{rawDate}");
			}
		}

		var points = prices.OrderBy(pair => pair.Key).Select(pair => new PricePoint(pair.Key, pair.Value)).ToList();
		TradingDayFilter.RemoveIncompleteDay(points, "cn", DateTimeOffset.UtcNow);
		return points;
	}

	private static bool TryReadClose(JsonElement element, out decimal close)
	{
		return element.ValueKind == JsonValueKind.Number
			? element.TryGetDecimal(out close)
			: decimal.TryParse(element.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out close);
	}
}
