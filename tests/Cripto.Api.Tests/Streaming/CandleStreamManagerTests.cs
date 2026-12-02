using Cripto.Api.Domain;
using Cripto.Api.Streaming;
using Cripto.Api.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cripto.Api.Tests.Streaming;

public class CandleStreamManagerTests
{
    private readonly FakeMarketDataProvider _provider = new();
    private readonly FakeHubContext _hub = new();
    private readonly CandleStreamManager _manager;

    public CandleStreamManagerTests() =>
        _manager = new CandleStreamManager(_provider, _hub, NullLogger<CandleStreamManager>.Instance);

    [Fact]
    public async Task Two_subscribers_share_one_stream()
    {
        await _manager.SubscribeAsync("a", "BTCUSDT", CandleInterval.M1);
        await _manager.SubscribeAsync("b", "BTCUSDT", CandleInterval.M1);

        await Eventually.True(() => _provider.StreamsOpened == 1);
        Assert.Equal(1, _manager.ActiveStreamCount);
    }

    [Fact]
    public async Task Last_unsubscribe_cancels_stream()
    {
        await _manager.SubscribeAsync("a", "BTCUSDT", CandleInterval.M1);
        await _manager.SubscribeAsync("b", "BTCUSDT", CandleInterval.M1);
        await Eventually.True(() => _provider.StreamsOpened == 1);

        await _manager.UnsubscribeAsync("a", "BTCUSDT", CandleInterval.M1);
        Assert.Equal(1, _manager.ActiveStreamCount);
        await _manager.UnsubscribeAsync("b", "BTCUSDT", CandleInterval.M1);

        await Eventually.True(() => _provider.StreamsCancelled == 1);
        Assert.Equal(0, _manager.ActiveStreamCount);
    }

    [Fact]
    public async Task Disconnect_releases_all_subscriptions_of_connection()
    {
        await _manager.SubscribeAsync("a", "BTCUSDT", CandleInterval.M1);
        await _manager.SubscribeAsync("a", "ETHUSDT", CandleInterval.M5);
        await Eventually.True(() => _provider.StreamsOpened == 2);

        await _manager.DisconnectAsync("a");

        await Eventually.True(() => _provider.StreamsCancelled == 2);
        Assert.Equal(0, _manager.ActiveStreamCount);
    }

    [Fact]
    public async Task Subscribe_normalizes_symbol()
    {
        await _manager.SubscribeAsync("a", "btcusdt", CandleInterval.M1);
        await _manager.SubscribeAsync("b", "BTCUSDT", CandleInterval.M1);

        await Eventually.True(() => _provider.StreamsOpened == 1);
        Assert.Equal(1, _manager.ActiveStreamCount);
    }

    [Fact]
    public async Task Candles_are_broadcast_to_group_with_symbol_and_interval()
    {
        await _manager.SubscribeAsync("a", "BTCUSDT", CandleInterval.M1);
        await Eventually.True(() => _provider.StreamsOpened == 1);

        _provider.Emit("BTCUSDT", CandleInterval.M1, FakeMarketDataProvider.SampleCandle);

        await Eventually.True(() => !_hub.Sent.IsEmpty);
        var sent = Assert.Single(_hub.Sent);
        Assert.Equal("BTCUSDT|M1", sent.Group);
        Assert.Equal("candle", sent.Method);
        Assert.Equal(new CandleUpdate("BTCUSDT", CandleInterval.M1, FakeMarketDataProvider.SampleCandle), sent.Args[0]);
    }

    [Fact]
    public async Task Subscribe_unsupported_interval_throws()
    {
        await Assert.ThrowsAsync<IntervalNotSupportedException>(
            () => _manager.SubscribeAsync("a", "BTCUSDT", CandleInterval.M45));
        Assert.Equal(0, _manager.ActiveStreamCount);
    }

    [Fact]
    public async Task Ended_stream_is_removed_so_next_subscriber_restarts_it()
    {
        await _manager.SubscribeAsync("a", "BTCUSDT", CandleInterval.M1);
        await Eventually.True(() => _provider.StreamsOpened == 1);

        _provider.Complete("BTCUSDT", CandleInterval.M1);
        await Eventually.True(() => _manager.ActiveStreamCount == 0);

        await _manager.SubscribeAsync("b", "BTCUSDT", CandleInterval.M1);
        await Eventually.True(() => _provider.StreamsOpened == 2);
        Assert.Equal(1, _manager.ActiveStreamCount);
    }
}
