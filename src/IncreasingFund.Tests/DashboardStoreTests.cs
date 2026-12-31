using IncreasingFund.Domain.Models;
using IncreasingFund.Infrastructure.Persistence;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class DashboardStoreTests
{
	[TestMethod]
	public async Task ReadAcceptsTrailingNewline()
	{
		var path = CreateTemporaryPath();
		try
		{
			await File.WriteAllTextAsync(
				path,
				"window.MARKET_DATA={\"updatedAt\":\"2026-12-31T00:00:00+00:00\",\"source\":\"test\",\"markets\":[]};\n");

			var result = await DashboardStore.ReadAsync(path);

			Assert.IsNotNull(result);
			Assert.AreEqual("test", result.Source);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public async Task ReadDistinguishesMissingFileFromWrongSnapshotType()
	{
		var path = CreateTemporaryPath();
		try
		{
			Assert.IsNull(await DashboardStore.ReadAsync(path));
			await File.WriteAllTextAsync(path, "window.PORTFOLIO_OTC_DATA=[];");
			await Assert.ThrowsExactlyAsync<InvalidDataException>(() => DashboardStore.ReadAsync(path));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public async Task WriteProducesCompactReadableUnicode()
	{
		var path = CreateTemporaryPath();
		var dashboard = new MarketDashboard(
			new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero),
			"腾讯行情",
			[]);
		try
		{
			await DashboardStore.WriteAsync(path, dashboard);

			var content = await File.ReadAllTextAsync(path);

			Assert.IsFalse(content.Contains('\n'));
			StringAssert.Contains(content, "\"source\":\"腾讯行情\"");
			Assert.IsFalse(content.Contains("\\u817E", StringComparison.Ordinal));
		}
		finally
		{
			File.Delete(path);
		}
	}

	private static string CreateTemporaryPath() =>
		Path.Combine(Path.GetTempPath(), $"increasing-fund-{Guid.NewGuid():N}.js");
}
