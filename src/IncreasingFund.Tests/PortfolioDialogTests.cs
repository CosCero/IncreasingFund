using System.Diagnostics;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class PortfolioDialogTests
{
	[TestMethod]
	public Task SwitchingStockSeriesKeepsDialogSizeAndChartPosition() => RunInBrowserAsync("""
		const dialog = document.querySelector("dialog");
		for (const otc of [false, true]) {
			await navigate(otc ? "#portfolio-otc" : "#portfolio-exchange");
			document.querySelector("#allocations button").click();
			const choices = document.querySelectorAll("#assetChoices button");
			if (!dialog.open || choices.length !== 3) throw Error("Stock dialog unavailable");
			for (const width of [920, 600, 375]) {
				dialog.style.width = `${width}px`;
				const layouts = new Set();
				for (const button of choices) {
					button.click();
					const title = document.querySelector("#dialogTitle");
					if (width === 920 && title.offsetHeight > 30) throw Error(title.innerText);
					layouts.add([dialog.offsetWidth, dialog.offsetHeight, document.querySelector("#chart").offsetTop].join(":"));
				}
				if (layouts.size !== 1) throw Error([...layouts].join(", "));
			}
			dialog.close();
		}
		""");

	[TestMethod]
	public Task MonthlyRangeRequiresTwentyThreeClosingPrices() => RunInBrowserAsync("""
		await navigate("#portfolio-exchange");
		const end = document.querySelector("#end");
		for (const count of [22, 23, 30]) {
			end.value = PORTFOLIO_EXCHANGE_DATA[count - 1].date;
			end.dispatchEvent(new Event("change", { bubbles: true }));
			document.querySelector("#allocations button").click();
			const month = document.querySelector('[data-range="22"]');
			if (!month || month.hidden || month.disabled !== (count === 22)) throw Error("Invalid monthly range");
			month.click();
			if (count >= 23 && document.querySelector("#chart path").getAttribute("d").split("L").length !== 23)
				throw Error("Missing starting price");
			document.querySelector("dialog").close();
		}
		""");

	[TestMethod]
	public Task RebalancesAtExactLowerThreshold() => RunInBrowserAsync("""
		window.PORTFOLIO_OTC_DATA = [2.55, 1.35].map((gold, i) => ({
			date: `2024-01-0${i + 2}`, gold, nasdaq: 1, dividend: 1, dividendTotal: 1, cash: 1, longBond: 1
		}));
		await navigate("#portfolio-otc");
		const rule = document.querySelector("#rebalance");
		rule.value = "threshold";
		rule.dispatchEvent(new Event("change", { bubbles: true }));
		const title = document.querySelector("#stepTitle").textContent;
		if (!title.includes("黄金 15.00% 触发阈值")) throw Error(title);
		""");

	[TestMethod]
	public Task LoadsOnlyRequestedSnapshotsAndReusesThem() => RunInBrowserAsync("""
		if (!window.MARKET_DATA || window.PORTFOLIO_EXCHANGE_DATA || window.PORTFOLIO_OTC_DATA)
			throw Error("Unexpected initial snapshots");
		const card = document.querySelector(".market-card");
		await navigate("#portfolio-otc");
		if (!window.PORTFOLIO_OTC_DATA || window.PORTFOLIO_EXCHANGE_DATA) throw Error("Unexpected portfolio snapshots");
		const data = window.PORTFOLIO_OTC_DATA;
		await navigate("#markets");
		if (!card || document.querySelector(".market-card") !== card) throw Error("Market cards recreated");
		await navigate("#portfolio-otc");
		if (window.PORTFOLIO_OTC_DATA !== data) throw Error("Portfolio reloaded");
		""");

	private static async Task RunInBrowserAsync(string script)
	{
		var web = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "src", "IncreasingFund.Web"));
		var index = Path.Combine(web, "index.html");
		var html = File.ReadAllText(index).Replace("<head>", $"<head><base href=\"{new Uri(index).AbsoluteUri}\">");
		var test = Path.Combine(Path.GetTempPath(), $"portfolio-{Guid.NewGuid():N}.html");
		try
		{
			File.WriteAllText(test, html.Replace("</body>", $$"""
				<script>
				window.onerror = message => document.body.textContent = message;
				async function navigate(hash) {
					history.replaceState(null, "", location.pathname + hash);
					window.dispatchEvent(new HashChangeEvent("hashchange"));
					const status = document.querySelector("#updatedAt");
					while (status.textContent.startsWith("正在")) await new Promise(resolve => setTimeout(resolve, 10));
					if (status.textContent.includes("失败")) throw Error(status.textContent);
				}
				window.addEventListener("load", async () => {
					try {
						{{script}}
						document.body.textContent = "PASS";
					} catch (error) {
						document.body.textContent = error.stack;
					}
				});
				</script></body>
				"""));
			var browser = OperatingSystem.IsWindows()
				? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe")
				: "google-chrome";
			using var process = Process.Start(new ProcessStartInfo(browser)
			{
				UseShellExecute = false,
				RedirectStandardOutput = true,
				ArgumentList = { "--headless", "--window-size=1280,1100", "--virtual-time-budget=5000", "--dump-dom", new Uri(test).AbsoluteUri }
			})!;
			var output = await process.StandardOutput.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(30));
			Assert.IsTrue(output.Contains("<body>PASS", StringComparison.Ordinal), output[^Math.Min(300, output.Length)..]);
		}
		finally
		{
			File.Delete(test);
		}
	}
}
