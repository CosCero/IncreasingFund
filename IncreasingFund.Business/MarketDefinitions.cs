namespace IncreasingFund.Business;

public static class MarketDefinitions
{
    public static IReadOnlyList<MarketDefinition> All { get; } =
    [
        new("sh_index", "上证指数", "000001", "A股", "cn", "sh000001", "sh510210", "上证指数ETF"),
        new("csi300", "沪深300", "000300", "A股", "cn", "sh000300", "sh510300", "沪深300ETF"),
        new("cyb", "创业板指", "399006", "A股", "cn", "sz399006", "sz159915", "创业板ETF"),
        new("star50", "科创50", "000688", "A股", "cn", "sh000688", "sh588000", "科创50ETF"),
        new("hsi", "恒生指数", "HSI", "港股", "hk", "hkHSI", "sz159920", "恒生ETF"),
        new("hstech", "恒生科技", "HSTECH", "港股", "hk", "hkHSTECH", "sh513130", "恒生科技ETF"),
        new("spx", "标普500", "S&P 500", "美股", "us", "usINX", "sh513500", "标普500ETF"),
        new("ndx", "纳斯达克100", "NASDAQ 100", "美股", "us", "usNDX", "sh513100", "纳指ETF"),
        new("dji", "道琼斯指数", "DOW JONES", "美股", "us", "usDJI", "sh513400", "道琼斯ETF"),
        new("nikkei_etf", "日经225ETF", "513880", "亚太与欧洲", "cn", "sh513880", "sh513880", "日经225ETF"),
        new("dax_etf", "德国ETF", "513030", "亚太与欧洲", "cn", "sh513030", "sh513030", "德国ETF")
    ];
}
