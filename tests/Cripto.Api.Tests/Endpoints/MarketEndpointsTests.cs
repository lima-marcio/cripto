using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cripto.Api.Domain;
using Cripto.Api.Providers;
using Cripto.Api.Tests.Fakes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cripto.Api.Tests.Endpoints;

public class MarketEndpointsTests : IDisposable
{
    private readonly FakeMarketDataProvider _provider = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public MarketEndpointsTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IMarketDataProvider>();
            s.AddSingleton<IMarketDataProvider>(_provider);
        }));
        _client = _factory.CreateClient();
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Instruments_returns_provider_list()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>("/api/instruments");

        Assert.Equal("BTCUSDT", json[0].GetProperty("symbol").GetString());
        Assert.Equal("BTC", json[0].GetProperty("baseAsset").GetString());
        Assert.Equal("USDT", json[0].GetProperty("quoteAsset").GetString());
    }

    [Fact]
    public async Task Intervals_returns_ten_with_supported_flag()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>("/api/intervals");

        Assert.Equal(10, json.GetArrayLength());
        Assert.Equal("S30", json[0].GetProperty("id").GetString());
        Assert.Equal("30s", json[0].GetProperty("label").GetString());
        var byId = json.EnumerateArray().ToDictionary(e => e.GetProperty("id").GetString()!);
        Assert.False(byId["M2"].GetProperty("supported").GetBoolean());
        Assert.True(byId["M5"].GetProperty("supported").GetBoolean());
    }

    [Fact]
    public async Task Candles_returns_candles_with_default_limit()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>("/api/candles?symbol=BTCUSDT&interval=M5");

        Assert.Equal(500, _provider.LastLimit);
        Assert.Equal(1.5m, json[0].GetProperty("close").GetDecimal());
        Assert.True(json[0].GetProperty("isClosed").GetBoolean());
        Assert.Equal(FakeMarketDataProvider.SampleCandle.OpenTime, json[0].GetProperty("openTime").GetDateTimeOffset());
    }

    [Fact]
    public async Task Candles_returns_400_for_unsupported_interval()
    {
        var response = await _client.GetAsync("/api/candles?symbol=BTCUSDT&interval=M10");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public async Task Candles_rejects_limit_out_of_range(int limit)
    {
        var response = await _client.GetAsync($"/api/candles?symbol=BTCUSDT&interval=M1&limit={limit}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(_provider.LastSymbol);
    }

    [Fact]
    public async Task Candles_normalizes_symbol_to_upper()
    {
        await _client.GetAsync("/api/candles?symbol=btcusdt&interval=M1");

        Assert.Equal("BTCUSDT", _provider.LastSymbol);
    }

    [Fact]
    public async Task Candles_returns_404_when_instrument_not_found()
    {
        _provider.ThrowOnRequest = new InstrumentNotFoundException("NOPE");

        var response = await _client.GetAsync("/api/candles?symbol=NOPE&interval=M1");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Candles_returns_502_when_provider_unavailable()
    {
        _provider.ThrowOnRequest = new MarketDataUnavailableException("down");

        var response = await _client.GetAsync("/api/candles?symbol=BTCUSDT&interval=M1");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task History_returns_candles_for_range()
    {
        var response = await _client.GetAsync("/api/history?symbol=btcusdt&range=Week1");
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HistoryRange.Week1, _provider.LastRange);
        Assert.Equal("BTCUSDT", _provider.LastSymbol);
        Assert.Equal(1, json.GetArrayLength());
    }
}
