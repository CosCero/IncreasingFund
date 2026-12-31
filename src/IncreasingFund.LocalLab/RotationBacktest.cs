using System.Globalization;
using System.Text.Json;
using IncreasingFund.Application.Services;
using IncreasingFund.Infrastructure.MarketData;

internal static class RotationBacktest
{
	public static async Task RunAsync()
	{
		var path = Path.Combine("..", "IncreasingFund.Web", "portfolio-exchange.js");
		var content = await File.ReadAllTextAsync(path);
		const string prefix = "window.PORTFOLIO_EXCHANGE_DATA=";
		var end = content.IndexOf(';');
		if (!content.StartsWith(prefix, StringComparison.Ordinal) || end <= prefix.Length
			|| JsonSerializer.Deserialize<PortfolioDay[]>(content.AsSpan(prefix.Length, end - prefix.Length),
				new JsonSerializerOptions(JsonSerializerDefaults.Web)) is not { Length: >= 2 } days)
		{
			throw new InvalidDataException($"无效的场内组合快照：{path}");
		}

		using var http = new HttpClient();
		http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 IncreasingFund/1.0");
		http.DefaultRequestHeaders.Referrer = new Uri("https://quote.eastmoney.com/");
		var start = days[0].Date;
		var finish = days[^1].Date;
		var index = await LoadIndexAsync(http, start, finish);
		var etf = (await new EastMoneyMarketDataSource(http).GetAdjustedHistoryAsync("0.159915", start, finish))
			.ToDictionary(point => point.Date, point => point.Close);

		Console.WriteLine($"场内年度再平衡 {start:yyyy-MM-dd} — {finish:yyyy-MM-dd}，{days.Length} 日");
		Console.WriteLine("信号日 → 换仓日：399006 / H30269，次日收盘切换");
		var rotated = Rotate(days, index, etf);
		Console.WriteLine("组合\t累计收益\t年化收益\t最大回撤\t年化波动");
		Console.WriteLine($"原版\t{Calculate(days)}");
		Console.WriteLine($"轮动\t{Calculate(rotated.Select(r => r.Day).ToArray())}");

		var report = Path.GetFullPath(Path.Combine("..", "..", "artifacts", "rotation.html"));
		Directory.CreateDirectory(Path.GetDirectoryName(report)!);
		var data = JsonSerializer.Serialize(rotated.Select(r => new
		{
			r.Day.Date, r.Day.Nasdaq, r.Day.Dividend, r.Day.DividendTotal, r.Day.Gold,
			r.Day.LongBond, r.Day.Cash, r.Holding, r.Signal
		}),
			new JsonSerializerOptions(JsonSerializerDefaults.Web));
		var exchange = prefix + data + content[end..] + """

			window.PORTFOLIO_EXCHANGE_SLEEVE = {
				name: "红利低波 / 创业板轮动",
				description: "399006 ÷ H30269 低于 0.19 转入创业板 ETF（159915 后复权），高于 0.34 转回红利低波。次日收盘切换，区间起点沿用历史信号。"
			};
			document.querySelector('a[href="#portfolio-exchange"]').textContent = "永久投资组合（场内 · 本地轮动）";
			document.querySelector(".brand").href = "#portfolio-exchange";
			if (!location.hash) location.hash = "portfolio-exchange";
			""";
		Task<string> Read(string file) => File.ReadAllTextAsync(Path.Combine("..", "IncreasingFund.Web", file));
		var html = (await Read("index.html")).Replace("<link rel=\"stylesheet\" href=\"styles.css\">",
			$"<style>{await Read("styles.css")}</style>");
		foreach (var file in new[] { "data.js", "portfolio-exchange.js", "portfolio-otc.js", "portfolio.js", "app.js" })
		{
			var script = file == "portfolio-exchange.js" ? exchange : await Read(file);
			html = html.Replace($"<script src=\"{file}\"></script>",
				$"<script>{script.Replace("</script", "<\\/script", StringComparison.OrdinalIgnoreCase)}</script>");
		}
		await File.WriteAllTextAsync(report, html);
		Console.WriteLine($"本地报告：{report}");
	}

	// 信号需要未复权点位，不能使用 ETF 后复权行情接口。
	private static async Task<Dictionary<DateOnly, decimal>> LoadIndexAsync(HttpClient http, DateOnly start, DateOnly end)
	{
		var url = "https://push2his.eastmoney.com/api/qt/stock/kline/get?secid=0.399006"
			+ $"&fields1=f1,f2,f3&fields2=f51,f53&klt=101&fqt=0&beg={start:yyyyMMdd}&end={end:yyyyMMdd}&lmt=10000";
		await using var stream = await http.GetStreamAsync(url);
		using var json = await JsonDocument.ParseAsync(stream);
		return json.RootElement.GetProperty("data").GetProperty("klines").EnumerateArray()
			.Select(row => row.GetString()!.Split(','))
			.ToDictionary(fields => DateOnly.ParseExact(fields[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
				fields => decimal.Parse(fields[1], CultureInfo.InvariantCulture));
	}

	private record RotatedDay(PortfolioDay Day, string Holding, string? Signal);

	private static List<RotatedDay> Rotate(PortfolioDay[] days, Dictionary<DateOnly, decimal> index,
		Dictionary<DateOnly, decimal> etf)
	{
		var result = new List<RotatedDay> { new(days[0], "红利低波", null) };
		var growth = false;
		for (var i = 1; i < days.Length; i++)
		{
			var prev = days[i - 1];
			var day = days[i];
			var last = result[^1].Day;
			var factor = growth ? Price(etf, day.Date) / Price(etf, prev.Date) : 1;
			var rotated = day with
			{
				Dividend = last.Dividend * (growth ? factor : day.Dividend / prev.Dividend),
				DividendTotal = last.DividendTotal * (growth ? factor : day.DividendTotal / prev.DividendTotal)
			};
			var ratio = Price(index, prev.Date) / prev.Dividend;
			string? signal = null;
			if (growth ? ratio > .34m : ratio < .19m)
			{
				Price(etf, day.Date);
				growth = !growth;
				signal = $"{prev.Date:yyyy-MM-dd} 比值 {ratio:F6}";
				Console.WriteLine($"{prev.Date:yyyy-MM-dd} → {day.Date:yyyy-MM-dd}：{ratio:F6}，"
					+ (growth ? "创业板 ETF" : "红利低波"));
			}
			result.Add(new(rotated, growth ? "创业板 ETF" : "红利低波", signal));
		}
		return result;
	}

	private static string Calculate(PortfolioDay[] days)
	{
		decimal nasdaq = .15m, sleeve = .10m, gold = .25m, bond = .25m, cash = .25m;
		decimal value = 1, peak = 1, drawdown = 0;
		var returns = new List<double>();
		for (var i = 1; i < days.Length; i++)
		{
			var prev = days[i - 1];
			var day = days[i];
			nasdaq *= day.Nasdaq / prev.Nasdaq;
			sleeve *= day.DividendTotal / prev.DividendTotal;
			gold *= day.Gold / prev.Gold;
			bond *= day.LongBond / prev.LongBond;
			cash *= day.Cash / prev.Cash;
			var previous = value;
			value = nasdaq + sleeve + gold + bond + cash;
			returns.Add((double)(value / previous - 1));
			peak = Math.Max(peak, value);
			drawdown = Math.Min(drawdown, value / peak - 1);

			if (i + 1 < days.Length && day.Date.Year != days[i + 1].Date.Year)
			{
				nasdaq = value * .15m;
				sleeve = value * .10m;
				gold = bond = cash = value * .25m;
			}
		}

		var elapsed = days[^1].Date.DayNumber - days[0].Date.DayNumber;
		var annual = Math.Pow((double)value, 365.2425 / elapsed) - 1;
		var mean = returns.Average();
		var volatility = returns.Count > 1
			? Math.Sqrt(252 * returns.Sum(r => (r - mean) * (r - mean)) / (returns.Count - 1)).ToString("P2")
			: "—";
		return $"{value - 1:P2}\t{annual:P2}\t{drawdown:P2}\t{volatility}";
	}

	private static decimal Price(Dictionary<DateOnly, decimal> prices, DateOnly date) =>
		prices.TryGetValue(date, out var price) && price > 0
			? price : throw new InvalidDataException($"缺少有效创业板行情：{date:yyyy-MM-dd}");
}
