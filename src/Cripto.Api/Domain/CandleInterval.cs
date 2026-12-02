namespace Cripto.Api.Domain;

public enum CandleInterval { S30, M1, M2, M3, M5, M10, M15, M30, M45, H1 }

public static class IntervalCatalog
{
    public static IReadOnlyList<(CandleInterval Id, string Label)> All { get; } =
    [
        (CandleInterval.S30, "30s"),
        (CandleInterval.M1, "1m"),
        (CandleInterval.M2, "2m"),
        (CandleInterval.M3, "3m"),
        (CandleInterval.M5, "5m"),
        (CandleInterval.M10, "10m"),
        (CandleInterval.M15, "15m"),
        (CandleInterval.M30, "30m"),
        (CandleInterval.M45, "45m"),
        (CandleInterval.H1, "1h"),
    ];
}
