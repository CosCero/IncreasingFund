using IncreasingFund.Domain.Models;

namespace IncreasingFund.Updater.Configuration;

public static class MarketDefinitions
{
    public static IReadOnlyList<MarketDefinition> All { get; } =
    [
        new("sh_index", "上证指数", "000001", "A股", "cn", "sh000001", "1.000001", "sh510210", "1.510210", "上证指数ETF"),
        new("csi300", "沪深300", "000300", "A股", "cn", "sh000300", "1.000300", "sh510300", "1.510300", "沪深300ETF"),
        new("cyb", "创业板指", "399006", "A股", "cn", "sz399006", "0.399006", "sz159915", "0.159915", "创业板ETF"),
        new("star50", "科创50", "000688", "A股", "cn", "sh000688", "1.000688", "sh588000", "1.588000", "科创50ETF"),
        new("hsi", "恒生指数", "HSI", "港股", "hk", "hkHSI", "100.HSI", "sz159920", "0.159920", "恒生ETF"),
        new("hstech", "恒生科技", "HSTECH", "港股", "hk", "hkHSTECH", "124.HSTECH", "sh513130", "1.513130", "恒生科技ETF"),
        new("spx", "标普500", "S&P 500", "美股", "us", "usINX", "100.SPX", "sh513500", "1.513500", "标普500ETF"),
        new("ndx", "纳斯达克100", "NASDAQ 100", "美股", "us", "usNDX", "100.NDX", "sh513100", "1.513100", "纳指ETF"),
        new("dji", "道琼斯指数", "DOW JONES", "美股", "us", "usDJI", "100.DJIA", "sh513400", "1.513400", "道琼斯ETF"),
        new("nikkei_etf", "日经225ETF", "513880", "亚太与欧洲", "cn", "sh513880", "1.513880", "sh513880", "1.513880", "日经225ETF"),
        new("dax_etf", "德国ETF", "513030", "亚太与欧洲", "cn", "sh513030", "1.513030", "sh513030", "1.513030", "德国ETF")
    ];
}
