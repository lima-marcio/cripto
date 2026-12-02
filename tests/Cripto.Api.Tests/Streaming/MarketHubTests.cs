using System.Text.Json.Serialization;
using Cripto.Api.Domain;
using Cripto.Api.Providers;
using Cripto.Api.Streaming;
using Cripto.Api.Tests.Fakes;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cripto.Api.Tests.Streaming;

public class MarketHubTests : IAsyncLifetime
{
    private readonly FakeMarketDataProvider _provider = new();
    private WebApplicationFactory<Program> _factory = null!;
    private HubConnection _connection = null!;

    public async Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IMarketDataProvider>();
            s.AddSingleton<IMarketDataProvider>(_provider);
        }));
        var server = _factory.Server;
        _connection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, "/hubs/market"), o =>
            {
                o.Transports = HttpTransportType.LongPolling;
                o.HttpMessageHandlerFactory = _ => server.CreateHandler();
            })
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();
        await _connection.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Subscribe_rejects_unsupported_interval()
    {
        await Assert.ThrowsAsync<HubException>(
            () => _connection.InvokeAsync("Subscribe", "BTCUSDT", CandleInterval.M45));
    }

    [Fact]
    public async Task Subscribed_client_receives_candle_updates()
    {
        var received = new TaskCompletionSource<CandleUpdate>();
        _connection.On<CandleUpdate>("candle", u => received.TrySetResult(u));

        await _connection.InvokeAsync("Subscribe", "btcusdt", CandleInterval.M1);
        await Eventually.True(() => _provider.StreamsOpened == 1);
        _provider.Emit("BTCUSDT", CandleInterval.M1, FakeMarketDataProvider.SampleCandle);

        var update = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(new CandleUpdate("BTCUSDT", CandleInterval.M1, FakeMarketDataProvider.SampleCandle), update);
    }

    [Fact]
    public async Task Closing_connection_releases_stream()
    {
        await _connection.InvokeAsync("Subscribe", "BTCUSDT", CandleInterval.M1);
        await Eventually.True(() => _provider.StreamsOpened == 1);

        await _connection.StopAsync();

        await Eventually.True(() => _provider.StreamsCancelled == 1);
    }
}
