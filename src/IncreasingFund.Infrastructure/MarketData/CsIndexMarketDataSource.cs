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
		var data = document.RootElement.GetProperty("data");
		if (data.ValueKind is not JsonValueKind.Array)
		{
			throw new InvalidDataException($"中证官网未返回 {request.CsIndexCode} 的日线数组。");
		}

		var points = new List<PricePoint>();
		foreach (var item in data.EnumerateArray())
		{
			if (!item.TryGetProperty("tradeDate", out var dateElement)
				|| !item.TryGetProperty("close", out var closeElement)
				|| !TryReadClose(closeElement, out var close))
			{
				continue;
			}

			var rawDate = dateElement.GetString()?.Replace("-", string.Empty, StringComparison.Ordinal);
			if (DateOnly.TryParseExact(rawDate, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
			{
				points.Add(new PricePoint(date, close));
			}
		}

		points = points.DistinctBy(point => point.Date).OrderBy(point => point.Date).ToList();
		TradingDayFilter.RemoveIncompleteDay(points, "cn", DateTimeOffset.UtcNow);
		return points;
	}

	private static bool TryReadClose(JsonElement element, out decimal close)
	{
		if (element.ValueKind is JsonValueKind.Number && element.TryGetDecimal(out close))
		{
			return true;
		}

		return decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out close);
	}
}
