using Cripto.Api.Domain;
using Cripto.Api.Providers.Binance;

namespace Cripto.Api.Tests.Providers.Binance;

public class BinanceIntervalMapTests
{
    [Theory]
    [InlineData(CandleInterval.M1, "1m")]
    [InlineData(CandleInterval.M3, "3m")]
    [InlineData(CandleInterval.M5, "5m")]
    [InlineData(CandleInterval.M15, "15m")]
    [InlineData(CandleInterval.M30, "30m")]
    [InlineData(CandleInterval.H1, "1h")]
    public void ToBinance_maps_supported(CandleInterval interval, string expected) =>
        Assert.Equal(expected, BinanceIntervalMap.ToBinance(interval));

    [Theory]
    [InlineData(CandleInterval.S30)]
    [InlineData(CandleInterval.M2)]
    [InlineData(CandleInterval.M10)]
    [InlineData(CandleInterval.M45)]
    public void ToBinance_throws_for_unsupported(CandleInterval interval) =>
        Assert.Throws<IntervalNotSupportedException>(() => BinanceIntervalMap.ToBinance(interval));

    [Fact]
    public void Supported_contains_only_native_intervals() =>
        Assert.Equal(
            new[] { CandleInterval.M1, CandleInterval.M3, CandleInterval.M5, CandleInterval.M15, CandleInterval.M30, CandleInterval.H1 },
            BinanceIntervalMap.Supported.Order());

    [Theory]
    [InlineData(HistoryRange.Day1, "5m", 288)]
    [InlineData(HistoryRange.Week1, "1h", 168)]
    [InlineData(HistoryRange.Month1, "4h", 180)]
    [InlineData(HistoryRange.Year1, "1d", 365)]
    public void ForHistory_maps_range(HistoryRange range, string interval, int limit) =>
        Assert.Equal((interval, limit), BinanceIntervalMap.ForHistory(range));
}
