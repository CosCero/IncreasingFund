using System.Text.Json;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Infrastructure.MarketData;

public sealed record FundHistory(IReadOnlyList<PricePoint> Unit, IReadOnlyList<PricePoint> Reinvested);

public sealed class FundHistorySource(HttpClient http)
{
	public async Task<FundHistory> GetAsync(string code)
	{
		var script = await http.GetStringAsync($"https://fund.eastmoney.com/pingzhongdata/{code}.js");
		try
		{
			return Parse(code, script);
		}
		catch (Exception error) when (error is InvalidOperationException or IndexOutOfRangeException
			or ArgumentOutOfRangeException or OverflowException or FormatException or KeyNotFoundException)
		{
			throw new InvalidDataException($"{code} 基金数据格式异常：{error.Message}", error);
		}
	}

	private static FundHistory Parse(string code, string script)
	{
		if (code == "000198")
		{
			using var income = ReadArray(script, "Data_millionCopiesIncome");
			var cash = new List<PricePoint>();
			var value = 1m;
			foreach (var row in income.RootElement.EnumerateArray())
			{
				var date = Date(row[0]);
				if ((cash.Count > 0 && date <= cash[^1].Date) || row[1].ValueKind != JsonValueKind.Number)
				{
					throw new InvalidDataException($"{code} 万份收益异常：{date}");
				}
				value *= 1 + row[1].GetDecimal() / 10000;
				cash.Add(new PricePoint(date, decimal.Round(value, 10)));
			}
			return new FundHistory(cash, cash);
		}

		using var units = ReadArray(script, "Data_netWorthTrend");
		using var cumulative = ReadArray(script, "Data_ACWorthTrend");
		var totals = new Dictionary<DateOnly, decimal>();
		foreach (var row in cumulative.RootElement.EnumerateArray())
		{
			if (row[1].ValueKind == JsonValueKind.Null) continue;
			var date = Date(row[0]);
			if (!totals.TryAdd(date, row[1].GetDecimal()))
			{
				throw new InvalidDataException($"{code} 累计净值日期重复：{date}");
			}
		}
		var raw = new List<PricePoint>();
		var adjusted = new List<PricePoint>();
		decimal shares = 1, previousDistribution = 0;
		foreach (var row in units.RootElement.EnumerateArray())
		{
			var date = Date(row.GetProperty("x"));
			if (!totals.TryGetValue(date, out var total) || row.GetProperty("y").ValueKind == JsonValueKind.Null)
			{
				Console.Error.WriteLine($"Skipped missing NAV: {code} {date:yyyy-MM-dd}");
				continue;
			}
			var unit = row.GetProperty("y").GetDecimal();
			if (unit <= 0 || (raw.Count > 0 && date <= raw[^1].Date))
			{
				throw new InvalidDataException($"{code} 净值异常：{date}");
			}
			// For these non-splitting funds the gap is cumulative distributions per unit.
			var distribution = decimal.Round(total - unit, 4);
			if (distribution < previousDistribution)
			{
				throw new InvalidDataException($"{code} 累计分红下降，请核对份额折算：{date} {previousDistribution} → {distribution}");
			}
			if (raw.Count > 0) shares *= 1 + (distribution - previousDistribution) / unit;
			previousDistribution = distribution;
			raw.Add(new PricePoint(date, unit));
			adjusted.Add(new PricePoint(date, decimal.Round(unit * shares, 10)));
		}
		return new FundHistory(raw, adjusted);
	}

	private static DateOnly Date(JsonElement timestamp) => DateOnly.FromDateTime(
		DateTimeOffset.FromUnixTimeMilliseconds(timestamp.GetInt64()).ToOffset(TimeSpan.FromHours(8)).DateTime);

	private static JsonDocument ReadArray(string script, string field)
	{
		var declaration = $"var {field}";
		var index = script.IndexOf(declaration, StringComparison.Ordinal);
		var assignment = index < 0 ? default : script.AsMemory(index + declaration.Length).TrimStart();
		var end = assignment.Span.IndexOf(';');
		if (end < 1 || assignment.Span[0] != '=') throw new InvalidDataException($"未找到完整基金数据：{field}");
		return JsonDocument.Parse(assignment[1..end]);
	}
}
