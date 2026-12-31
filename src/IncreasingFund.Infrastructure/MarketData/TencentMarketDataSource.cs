using System.Globalization;
using System.Text.Json;
using IncreasingFund.Application.Abstractions;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Infrastructure.MarketData;

public sealed class TencentMarketDataSource(HttpClient httpClient) : IMarketDataSource
{
    public string Name => "腾讯行情";

    public async Task<IReadOnlyList<PricePoint>> GetDailySeriesAsync(
        MarketDataRequest request,
        CancellationToken cancellationToken = default)
    {
        var path = request.Market == "us" ? "usfqkline/get" : "kline/kline";
        var adjustment = request.Market == "us" ? ",qfq" : string.Empty;
        var url = $"https://web.ifzq.gtimg.cn/appstock/app/{path}?param={request.TencentCode},day,,,1300{adjustment}";

        using var message = new HttpRequestMessage(HttpMethod.Get, url);
        message.Headers.UserAgent.ParseAdd("Mozilla/5.0 IncreasingFund/1.0");
        message.Headers.Referrer = new Uri("https://gu.qq.com/");

        using var response = await httpClient.SendAsync(message, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var quote = document.RootElement.GetProperty("data").GetProperty(request.TencentCode);
        var rows = quote.TryGetProperty("day", out var day) ? day : quote.GetProperty("qfqday");
        var points = rows.EnumerateArray()
            .Where(row => row.GetArrayLength() >= 3)
            .Select(row => new PricePoint(
                DateOnly.ParseExact(row[0].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                decimal.Parse(row[2].GetString()!, CultureInfo.InvariantCulture)))
            .OrderBy(point => point.Date)
            .ToList();

        TradingDayFilter.RemoveIncompleteDay(points, request.Market, DateTimeOffset.UtcNow);
        return points;
    }
}
