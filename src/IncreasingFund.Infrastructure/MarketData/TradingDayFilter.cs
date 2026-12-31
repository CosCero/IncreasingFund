using IncreasingFund.Domain.Models;

namespace IncreasingFund.Infrastructure.MarketData;

public static class TradingDayFilter
{
    public static void RemoveIncompleteDay(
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
