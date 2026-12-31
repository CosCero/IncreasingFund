using System.Text.Json;
using System.Text.Json.Serialization;

namespace IncreasingFund.Business;

public static class DashboardStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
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
            return null;
        }

        var json = content[prefix.Length..].Trim().TrimEnd(';');
        return JsonSerializer.Deserialize<MarketDashboard>(json, JsonOptions);
    }

    public static async Task WriteAsync(
        string path,
        MarketDashboard dashboard,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var payload = "window.MARKET_DATA=" + JsonSerializer.Serialize(dashboard, JsonOptions) + ";";
        await File.WriteAllTextAsync(path, payload, cancellationToken);
    }
}
