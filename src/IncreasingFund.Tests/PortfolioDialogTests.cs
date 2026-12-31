using System.Diagnostics;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class PortfolioDialogTests
{
	[TestMethod]
	public async Task SwitchingStockSeriesKeepsDialogSizeAndChartPosition()
	{
		var web = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "src", "IncreasingFund.Web"));
		var index = Path.Combine(web, "index.html");
		var html = File.ReadAllText(index).Replace("<head>", $"<head><base href=\"{new Uri(index).AbsoluteUri}\">");
		var test = Path.Combine(Path.GetTempPath(), $"portfolio-{Guid.NewGuid():N}.html");
		try
		{
			File.WriteAllText(test, html.Replace("</body>", """
				<script>
				window.onerror = message => document.body.textContent = message;
				const dialog = document.querySelector("dialog");
				for (const otc of [false, true]) {
					history.replaceState(null, "", location.pathname + (otc ? "#portfolio-otc" : "#portfolio-exchange"));
					window.dispatchEvent(new HashChangeEvent("hashchange"));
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
				document.body.textContent = "PASS";
				</script></body>
				"""));
			var browser = OperatingSystem.IsWindows()
				? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe")
				: "google-chrome";
			using var process = Process.Start(new ProcessStartInfo(browser)
			{
				UseShellExecute = false,
				RedirectStandardOutput = true,
				ArgumentList = { "--headless", "--window-size=1280,1100", "--dump-dom", new Uri(test).AbsoluteUri }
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
