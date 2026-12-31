using System.Net;
using System.Text;
using IncreasingFund.Domain.Models;
using IncreasingFund.Infrastructure.MarketData;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class CsIndexMarketDataSourceTests
{
	[TestMethod]
	public async Task GetDailySeriesParsesAndSortsOfficialResponse()
	{
		const string payload = """
			{"data":[
				{"tradeDate":"2026-01-05","close":"102.50"},
				{"tradeDate":"2026-01-02","close":101.25},
				{"tradeDate":"2026-01-01","close":null}
			]}
			""";
		using var client = new HttpClient(new JsonHandler(payload));
		var source = new CsIndexMarketDataSource(client);

		var result = await source.GetDailySeriesAsync(new MarketDataRequest(
			"cn", "", "", "H20269", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 5)));

		Assert.HasCount(2, result);
		Assert.AreEqual(new DateOnly(2026, 1, 2), result[0].Date);
		Assert.AreEqual(101.25m, result[0].Close);
		Assert.AreEqual(102.50m, result[1].Close);
	}

	[TestMethod]
	public async Task RejectsConflictingClosingPricesForSameDate()
	{
		using var client = new HttpClient(new JsonHandler("""
			{"data":[{"tradeDate":"20240102","close":101},{"tradeDate":"2024-01-02","close":102}]}
			"""));
		await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
			new CsIndexMarketDataSource(client).GetDailySeriesAsync(new MarketDataRequest("cn", "", "", "H20269")));
	}

	[TestMethod]
	public async Task GetDailySeriesRequiresCsIndexCode()
	{
		using var client = new HttpClient(new JsonHandler("{}"));
		var source = new CsIndexMarketDataSource(client);

		await Assert.ThrowsExactlyAsync<NotSupportedException>(() =>
			source.GetDailySeriesAsync(new MarketDataRequest("cn", "", "")));
	}

	private sealed class JsonHandler(string payload) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
		{
			Content = new StringContent(payload, Encoding.UTF8, "application/json")
		});
	}
}
