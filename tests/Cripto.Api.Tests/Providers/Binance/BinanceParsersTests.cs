using Cripto.Api.Domain;
using Cripto.Api.Providers.Binance;

namespace Cripto.Api.Tests.Providers.Binance;

public class BinanceParsersTests
{
    [Fact]
    public void ParseExchangeInfo_keeps_only_trading()
    {
        var json = """{"symbols":[{"symbol":"BTCUSDT","status":"TRADING","baseAsset":"BTC","quoteAsset":"USDT"},{"symbol":"OLDBTC","status":"BREAK","baseAsset":"OLD","quoteAsset":"BTC"}]}""";

        Assert.Equal(new[] { new Instrument("BTCUSDT", "BTC", "USDT") }, BinanceParsers.ParseExchangeInfo(json));
    }

    [Fact]
    public void ParseKlines_reads_array_and_marks_open_candle()
    {
        var json = """[[1700000000000,"1.0","2.0","0.5","1.5","10.0",1700000059999,"0",1,"0","0","0"],[1700000060000,"1.5","1.6","1.4","1.55","3.0",1700000119999,"0",1,"0","0","0"]]""";
        var now = DateTimeOffset.FromUnixTimeMilliseconds(1700000090000);

        var candles = BinanceParsers.ParseKlines(json, now);

        Assert.Equal(
            new Candle(DateTimeOffset.FromUnixTimeMilliseconds(1700000000000), 1.0m, 2.0m, 0.5m, 1.5m, 10.0m, true),
            candles[0]);
        Assert.False(candles[1].IsClosed);
    }

    [Fact]
    public void ParseKlineEvent_reads_k_object()
    {
        var json = """{"e":"kline","s":"BTCUSDT","k":{"t":1700000000000,"o":"1.0","h":"2.0","l":"0.5","c":"1.5","v":"10.0","x":false,"i":"1m"}}""";

        Assert.Equal(
            new Candle(DateTimeOffset.FromUnixTimeMilliseconds(1700000000000), 1.0m, 2.0m, 0.5m, 1.5m, 10.0m, false),
            BinanceParsers.ParseKlineEvent(json));
    }
}
