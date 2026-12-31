using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using IncreasingFund.Domain.Models;

namespace IncreasingFund.Infrastructure.Persistence;

public static class DashboardStore
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
	{
		WriteIndented = false,
		Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
		NumberHandling = JsonNumberHandling.Strict
	};

	public static async Task<MarketDashboard?> ReadAsync(string path, CancellationToken cancellationToken = default)
	{
		if (!File.Exists(path))
		{
			return null;
		}

		var content = await File.ReadAllTextAsync(path, cancellationToken);
		const string prefix = "window.MARKET_DATA=";
		if (!content.StartsWith(prefix, StringComparison.Ordinal))
		{
			throw new InvalidDataException($"无效的行情快照：{path}");
		}
		var json = content[prefix.Length..].Trim().TrimEnd(';');
		return JsonSerializer.Deserialize<MarketDashboard>(json, JsonOptions)
			?? throw new InvalidDataException($"空行情快照：{path}");
	}

	public static Task WriteAsync(
		string path,
		MarketDashboard dashboard,
		CancellationToken cancellationToken = default)
	{
		var payload = "window.MARKET_DATA=" + JsonSerializer.Serialize(dashboard, JsonOptions) + ";";
		return WriteScriptAsync(path, payload, cancellationToken);
	}

	public static async Task WriteScriptAsync(string path, string payload, CancellationToken cancellationToken = default)
	{
		path = Path.GetFullPath(path);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
		try
		{
			await File.WriteAllTextAsync(temporary, payload, cancellationToken);
			File.Move(temporary, path, overwrite: true);
		}
		finally
		{
			File.Delete(temporary);
		}
	}
}
