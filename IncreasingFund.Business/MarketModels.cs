namespace IncreasingFund.Business;

public sealed record MarketDefinition(
    string Key,
    string Name,
    string Symbol,
    string Region,
    string Market,
    string QuoteCode,
    string EtfCode,
    string EtfName);

public sealed record PricePoint(DateOnly Date, decimal Close);

public sealed record BuyTier(
    string Label,
    decimal IndexLevel,
    decimal EtfPrice,
    decimal DistancePercent);

public sealed record MarketSnapshot(
    string Key,
    string Name,
    string Symbol,
    string Region,
    string Market,
    decimal Price,
    DateOnly Date,
    decimal ChangePercent,
    decimal? MonthReturn,
    decimal? SixMonthReturn,
    decimal? YearReturn,
    string EtfCode,
    string EtfName,
    decimal EtfPrice,
    IReadOnlyList<BuyTier> BuyTiers,
    IReadOnlyList<PricePoint> Series);

public sealed record MarketDashboard(
    DateTimeOffset UpdatedAt,
    string Source,
    IReadOnlyList<MarketSnapshot> Markets);
