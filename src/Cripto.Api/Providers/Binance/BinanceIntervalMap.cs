using Cripto.Api.Domain;

namespace Cripto.Api.Providers.Binance;

public static class BinanceIntervalMap
{
    private static readonly Dictionary<CandleInterval, string> Map = new()
    {
        [CandleInterval.M1] = "1m",
        [CandleInterval.M3] = "3m",
        [CandleInterval.M5] = "5m",
        [CandleInterval.M15] = "15m",
        [CandleInterval.M30] = "30m",
        [CandleInterval.H1] = "1h",
    };

    public static IReadOnlySet<CandleInterval> Supported { get; } = Map.Keys.ToHashSet();

    public static string ToBinance(CandleInterval interval) =>
        Map.TryGetValue(interval, out var value) ? value : throw new IntervalNotSupportedException(interval);

    public static (string Interval, int Limit) ForHistory(HistoryRange range) => range switch
    {
        HistoryRange.Day1 => ("5m", 288),
        HistoryRange.Week1 => ("1h", 168),
        HistoryRange.Month1 => ("4h", 180),
        HistoryRange.Year1 => ("1d", 365),
        _ => throw new ArgumentOutOfRangeException(nameof(range), range, null),
    };
}
