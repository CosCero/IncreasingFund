using System.Net;
using IncreasingFund.Infrastructure.MarketData;

namespace IncreasingFund.Tests;

[TestClass]
public sealed class FundHistorySourceTests
{
	[TestMethod]
	public async Task ReinvestsOnlyNewDistributionsAtExDividendNav()
	{
		using var http = new HttpClient(new Handler("""
			var Data_netWorthTrend = [{"x":1704038400000,"y":1},{"x":1704124800000,"y":0.8},{"x":1704211200000,"y":1.2}];
			var Data_ACWorthTrend = [[1704038400000,1],[1704124800000,1],[1704211200000,1.4]];
			"""));
		var history = await new FundHistorySource(http).GetAsync("007466");
		Assert.AreEqual(new DateOnly(2024, 1, 1), history.Unit[0].Date);
		Assert.AreEqual(0.8m, history.Unit[1].Close);
		Assert.AreEqual(1m, history.Reinvested[1].Close);
		Assert.AreEqual(1.5m, history.Reinvested[2].Close);
	}

	[TestMethod]
	public async Task CompoundsMoneyFundIncomeBeforeTradingDayAlignment()
	{
		using var http = new HttpClient(new Handler(
			"var Data_millionCopiesIncome = [[1704384000000,1],[1704470400000,2],[1704556800000,3]];"));
		var history = await new FundHistorySource(http).GetAsync("000198");
		Assert.AreEqual(1.00060011m, history.Reinvested[^1].Close);
	}

	[TestMethod]
	[DataRow("[[1704470400000,1],[1704384000000,2]]")]
	[DataRow("[[1704384000000,1],[1704384000000,2]]")]
	[DataRow("[[1704384000000,null]]")]
	[DataRow("[[1704384000000]]")]
	[DataRow("[[\"bad timestamp\",1]]")]
	[DataRow("null")]
	public async Task RejectsInvalidIncomeBeforeCompounding(string rows)
	{
		using var http = new HttpClient(new Handler($"var Data_millionCopiesIncome = {rows};"));
		await Assert.ThrowsExactlyAsync<InvalidDataException>(() => new FundHistorySource(http).GetAsync("000198"));
	}

	private sealed class Handler(string script) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
			=> Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(script) });
	}
}
