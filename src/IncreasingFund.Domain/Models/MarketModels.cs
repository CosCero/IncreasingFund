namespace IncreasingFund.Domain.Models;

public sealed record MarketDefinition(
	string Key,
	string Name,
	string Symbol,
	string Region,
	string Market,
	string QuoteTencentCode,
	string QuoteEastMoneyCode,
	string EtfTencentCode,
	string EtfEastMoneyCode,
	string EtfName);

public sealed record MarketDataRequest(
	string Market,
	string TencentCode,
	string EastMoneyCode,
	string? CsIndexCode = null,
	DateOnly? StartDate = null,
	DateOnly? EndDate = null,
	DateOnly? MinimumLatestDate = null,
	int MinimumCount = 2);

public sealed record MarketDataResult(
	string Source,
	IReadOnlyList<PricePoint> Series);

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
	string DataSource,
	IReadOnlyList<BuyTier> BuyTiers,
	IReadOnlyList<PricePoint> Series,
	DateOnly? EtfDate = null);

public sealed record MarketDashboard(
	DateTimeOffset UpdatedAt,
	string Source,
	IReadOnlyList<MarketSnapshot> Markets);
