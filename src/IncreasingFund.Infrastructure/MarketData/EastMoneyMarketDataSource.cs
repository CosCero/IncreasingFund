using System.Globalization;
using System.Text.Json;
using IncreasingFund.Application.Abstractions;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Infrastructure.MarketData;

public sealed class EastMoneyMarketDataSource(HttpClient httpClient) : IMarketDataSource
{
	public string Name => "东方财富";

	public async Task<IReadOnlyList<PricePoint>> GetDailySeriesAsync(
		MarketDataRequest request,
		CancellationToken cancellationToken = default)
		=> await LoadAsync(request, "fqt=1&end=20500101&lmt=1300", cancellationToken);

	public Task<IReadOnlyList<PricePoint>> GetAdjustedHistoryAsync(
		string code, DateOnly start, DateOnly end, CancellationToken cancellationToken = default)
		=> LoadAsync(new MarketDataRequest("cn", "", code),
			$"fqt=2&beg={start:yyyyMMdd}&end={end:yyyyMMdd}&lmt=10000", cancellationToken);

	private async Task<IReadOnlyList<PricePoint>> LoadAsync(
		MarketDataRequest request, string range, CancellationToken cancellationToken)
	{
		var url = "https://push2his.eastmoney.com/api/qt/stock/kline/get"
			+ $"?secid={Uri.EscapeDataString(request.EastMoneyCode)}"
			+ $"&fields1=f1,f2,f3&fields2=f51,f53&klt=101&{range}";

		using var message = new HttpRequestMessage(HttpMethod.Get, url);
		message.Headers.UserAgent.ParseAdd("Mozilla/5.0 IncreasingFund/1.0");
		message.Headers.Referrer = new Uri("https://quote.eastmoney.com/");

		using var response = await httpClient.SendAsync(message, cancellationToken);
		response.EnsureSuccessStatusCode();
		await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
		using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
		var data = document.RootElement.GetProperty("data");
		if (data.ValueKind is JsonValueKind.Null || !data.TryGetProperty("klines", out var rows))
		{
			throw new InvalidDataException($"东方财富未返回 {request.EastMoneyCode} 的日线数据。");
		}

		var points = rows.EnumerateArray()
			.Select(row => row.GetString()!.Split(','))
			.Where(fields => fields.Length >= 2)
			.Select(fields => new PricePoint(
				DateOnly.ParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
				decimal.Parse(fields[1], CultureInfo.InvariantCulture)))
			.OrderBy(point => point.Date)
			.ToList();

		TradingDayFilter.RemoveIncompleteDay(points, request.Market, DateTimeOffset.UtcNow);
		return points;
	}
}
