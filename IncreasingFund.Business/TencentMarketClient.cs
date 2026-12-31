using System.Globalization;
using System.Text.Json;

namespace IncreasingFund.Business;

public sealed class TencentMarketClient(HttpClient httpClient)
{
    public async Task<IReadOnlyList<PricePoint>> GetDailySeriesAsync(
        string code,
        string market,
        CancellationToken cancellationToken = default)
    {
        var path = market == "us" ? "usfqkline/get" : "kline/kline";
        var adjustment = market == "us" ? ",qfq" : string.Empty;
        var url = $"https://web.ifzq.gtimg.cn/appstock/app/{path}?param={code},day,,,1300{adjustment}";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Mozilla/5.0 IncreasingFund/1.0");
        request.Headers.Referrer = new Uri("https://gu.qq.com/");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var quote = document.RootElement.GetProperty("data").GetProperty(code);
        var rows = quote.TryGetProperty("day", out var day)
            ? day
            : quote.GetProperty("qfqday");

        var points = rows.EnumerateArray()
            .Where(row => row.GetArrayLength() >= 3)
            .Select(row => new PricePoint(
                DateOnly.ParseExact(row[0].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                decimal.Parse(row[2].GetString()!, CultureInfo.InvariantCulture)))
            .OrderBy(point => point.Date)
            .ToList();

        RemoveIncompleteTradingDay(points, market, DateTimeOffset.UtcNow);
        return points;
    }

    internal static void RemoveIncompleteTradingDay(
        IList<PricePoint> points,
        string market,
        DateTimeOffset utcNow)
    {
        if (points.Count == 0)
        {
            return;
        }

        var (timeZone, closeTime) = market switch
        {
            "us" => (GetTimeZone("America/New_York", "Eastern Standard Time"), new TimeOnly(16, 20)),
            "hk" => (GetTimeZone("Asia/Shanghai", "China Standard Time"), new TimeOnly(16, 30)),
            _ => (GetTimeZone("Asia/Shanghai", "China Standard Time"), new TimeOnly(16, 0))
        };

        var local = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        var localDate = DateOnly.FromDateTime(local.DateTime);
        var localTime = TimeOnly.FromDateTime(local.DateTime);
        if (localTime < closeTime && points[^1].Date == localDate)
        {
            points.RemoveAt(points.Count - 1);
        }
    }

    private static TimeZoneInfo GetTimeZone(string iana, string windows)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(iana);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(windows);
        }
    }
}
