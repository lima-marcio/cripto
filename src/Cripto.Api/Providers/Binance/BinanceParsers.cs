using System.Globalization;
using System.Text.Json;
using Cripto.Api.Domain;

namespace Cripto.Api.Providers.Binance;

public static class BinanceParsers
{
    public static IReadOnlyList<Instrument> ParseExchangeInfo(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("symbols").EnumerateArray()
            .Where(s => s.GetProperty("status").GetString() == "TRADING")
            .Select(s => new Instrument(
                s.GetProperty("symbol").GetString()!,
                s.GetProperty("baseAsset").GetString()!,
                s.GetProperty("quoteAsset").GetString()!))
            .ToList();
    }

    // Kline array: [openTime, open, high, low, close, volume, closeTime, ...]
    public static IReadOnlyList<Candle> ParseKlines(string json, DateTimeOffset now)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.EnumerateArray()
            .Select(k => new Candle(
                DateTimeOffset.FromUnixTimeMilliseconds(k[0].GetInt64()),
                Dec(k[1]), Dec(k[2]), Dec(k[3]), Dec(k[4]), Dec(k[5]),
                DateTimeOffset.FromUnixTimeMilliseconds(k[6].GetInt64()) < now))
            .ToList();
    }

    public static Candle ParseKlineEvent(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var k = doc.RootElement.GetProperty("k");
        return new Candle(
            DateTimeOffset.FromUnixTimeMilliseconds(k.GetProperty("t").GetInt64()),
            Dec(k.GetProperty("o")), Dec(k.GetProperty("h")), Dec(k.GetProperty("l")),
            Dec(k.GetProperty("c")), Dec(k.GetProperty("v")),
            k.GetProperty("x").GetBoolean());
    }

    private static decimal Dec(JsonElement e) => decimal.Parse(e.GetString()!, NumberStyles.Float, CultureInfo.InvariantCulture);
}
