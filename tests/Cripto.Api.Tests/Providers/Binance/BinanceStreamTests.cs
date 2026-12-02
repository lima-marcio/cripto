using System.Net.WebSockets;
using Cripto.Api.Domain;
using Cripto.Api.Providers.Binance;
using Cripto.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Cripto.Api.Tests.Providers.Binance;

public class BinanceStreamTests
{
    private static string Event(long openTimeMs, string close) =>
        $$$"""{"e":"kline","s":"BTCUSDT","k":{"t":{{{openTimeMs}}},"o":"1.0","h":"2.0","l":"0.5","c":"{{{close}}}","v":"10.0","x":false,"i":"1m"}}""";

    private readonly FakeTimeProvider _time = new();
    private readonly List<Uri> _connectedTo = [];

    private BinanceMarketDataProvider Create(Queue<WebSocket> sockets) =>
        new(new HttpClient(), _time, Options.Create(new BinanceOptions()), NullLogger<BinanceMarketDataProvider>.Instance,
            (uri, _) =>
            {
                _connectedTo.Add(uri);
                return Task.FromResult(sockets.Dequeue());
            });

    [Fact]
    public async Task Stream_connects_to_kline_url()
    {
        using var cts = new CancellationTokenSource();
        var provider = Create(new Queue<WebSocket>([new FakeWebSocket([Event(1, "1.5")], failAfterMessages: false)]));

        await using var e = provider.StreamCandlesAsync("BTCUSDT", CandleInterval.M1, cts.Token).GetAsyncEnumerator();
        await e.MoveNextAsync();

        Assert.Equal("wss://stream.binance.com:9443/ws/btcusdt@kline_1m", _connectedTo[0].ToString());
    }

    [Fact]
    public async Task Stream_yields_parsed_candles()
    {
        using var cts = new CancellationTokenSource();
        var provider = Create(new Queue<WebSocket>([new FakeWebSocket([Event(1000, "1.5"), Event(2000, "1.7")], failAfterMessages: false)]));

        var received = new List<Candle>();
        await foreach (var candle in provider.StreamCandlesAsync("BTCUSDT", CandleInterval.M1, cts.Token))
        {
            received.Add(candle);
            if (received.Count == 2)
                cts.Cancel();
        }

        Assert.Equal([1.5m, 1.7m], received.Select(c => c.Close));
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(2000), received[1].OpenTime);
    }

    [Fact]
    public async Task Stream_ends_without_error_when_cancelled()
    {
        using var cts = new CancellationTokenSource();
        var provider = Create(new Queue<WebSocket>([new FakeWebSocket([], failAfterMessages: false)]));

        var e = provider.StreamCandlesAsync("BTCUSDT", CandleInterval.M1, cts.Token).GetAsyncEnumerator();
        var next = e.MoveNextAsync().AsTask();
        cts.Cancel();

        Assert.False(await next);
    }

    [Fact]
    public async Task Stream_reconnects_after_socket_failure()
    {
        using var cts = new CancellationTokenSource();
        var provider = Create(new Queue<WebSocket>([
            new FakeWebSocket([Event(1000, "1.5")], failAfterMessages: true),
            new FakeWebSocket([Event(2000, "1.7")], failAfterMessages: false),
        ]));

        await using var e = provider.StreamCandlesAsync("BTCUSDT", CandleInterval.M1, cts.Token).GetAsyncEnumerator();
        Assert.True(await e.MoveNextAsync());

        var next = e.MoveNextAsync().AsTask();
        while (!next.IsCompleted)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(10);
        }

        Assert.True(await next);
        Assert.Equal(1.7m, e.Current.Close);
        Assert.Equal(2, _connectedTo.Count);
    }
}
