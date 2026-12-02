using System.Net;
using Cripto.Api.Domain;
using Cripto.Api.Providers.Binance;
using Cripto.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Cripto.Api.Tests.Providers.Binance;

public class BinanceMarketDataProviderTests
{
    private const string ExchangeInfo = """{"symbols":[{"symbol":"BTCUSDT","status":"TRADING","baseAsset":"BTC","quoteAsset":"USDT"}]}""";
    private const string Klines = """[[1700000000000,"1.0","2.0","0.5","1.5","10.0",1700000059999,"0",1,"0","0","0"]]""";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.FromUnixTimeMilliseconds(1700000090000));

    private BinanceMarketDataProvider Create(StubHttpHandler handler) =>
        new(new HttpClient(handler), _time, Options.Create(new BinanceOptions()), NullLogger<BinanceMarketDataProvider>.Instance);

    [Fact]
    public async Task GetInstruments_caches_for_one_hour()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(ExchangeInfo));
        var provider = Create(handler);

        await provider.GetInstrumentsAsync(CancellationToken.None);
        await provider.GetInstrumentsAsync(CancellationToken.None);
        Assert.Single(handler.Requests);

        _time.Advance(TimeSpan.FromMinutes(61));
        var instruments = await provider.GetInstrumentsAsync(CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("BTCUSDT", instruments[0].Symbol);
    }

    [Fact]
    public async Task GetCandles_calls_klines_with_binance_interval()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(Klines));

        var candles = await Create(handler).GetCandlesAsync("BTCUSDT", CandleInterval.M5, 500, CancellationToken.None);

        Assert.Equal("https://api.binance.com/api/v3/klines?symbol=BTCUSDT&interval=5m&limit=500", handler.Requests[0].ToString());
        Assert.Single(candles);
    }

    [Fact]
    public async Task GetHistory_uses_range_mapping()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(Klines));

        await Create(handler).GetHistoryAsync("BTCUSDT", HistoryRange.Week1, CancellationToken.None);

        Assert.Equal("https://api.binance.com/api/v3/klines?symbol=BTCUSDT&interval=1h&limit=168", handler.Requests[0].ToString());
    }

    [Fact]
    public async Task GetCandles_unknown_symbol_throws_InstrumentNotFound()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json("""{"code":-1121,"msg":"Invalid symbol."}""", HttpStatusCode.BadRequest));

        await Assert.ThrowsAsync<InstrumentNotFoundException>(
            () => Create(handler).GetCandlesAsync("NOPE", CandleInterval.M1, 500, CancellationToken.None));
    }

    [Fact]
    public async Task GetCandles_binance_error_status_throws_Unavailable()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json("{}", HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<MarketDataUnavailableException>(
            () => Create(handler).GetCandlesAsync("BTCUSDT", CandleInterval.M1, 500, CancellationToken.None));
    }

    [Fact]
    public async Task GetCandles_network_failure_throws_Unavailable()
    {
        var handler = new StubHttpHandler(_ => throw new HttpRequestException("down"));

        await Assert.ThrowsAsync<MarketDataUnavailableException>(
            () => Create(handler).GetCandlesAsync("BTCUSDT", CandleInterval.M1, 500, CancellationToken.None));
    }
}
