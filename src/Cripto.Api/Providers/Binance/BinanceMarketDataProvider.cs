using System.Net;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Cripto.Api.Domain;
using Microsoft.Extensions.Options;

namespace Cripto.Api.Providers.Binance;

public sealed class BinanceMarketDataProvider : IMarketDataProvider
{
    private static readonly TimeSpan InstrumentsTtl = TimeSpan.FromHours(1);
    private const int InvalidSymbolCode = -1121;
    private static readonly TimeSpan InitialReconnectDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MaxReconnectDelay = TimeSpan.FromSeconds(30);

    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly BinanceOptions _options;
    private readonly ILogger<BinanceMarketDataProvider> _log;
    private readonly Func<Uri, CancellationToken, Task<WebSocket>> _connect;
    private readonly SemaphoreSlim _instrumentsLock = new(1, 1);
    private (IReadOnlyList<Instrument> Items, DateTimeOffset ExpiresAt)? _instruments;

    public BinanceMarketDataProvider(
        HttpClient http,
        TimeProvider time,
        IOptions<BinanceOptions> options,
        ILogger<BinanceMarketDataProvider> log)
        : this(http, time, options, log, ConnectClientWebSocketAsync)
    {
    }

    internal BinanceMarketDataProvider(
        HttpClient http,
        TimeProvider time,
        IOptions<BinanceOptions> options,
        ILogger<BinanceMarketDataProvider> log,
        Func<Uri, CancellationToken, Task<WebSocket>> connect)
    {
        _connect = connect;
        _http = http;
        _time = time;
        _options = options.Value;
        _log = log;
    }

    public IReadOnlySet<CandleInterval> SupportedIntervals => BinanceIntervalMap.Supported;

    public async Task<IReadOnlyList<Instrument>> GetInstrumentsAsync(CancellationToken ct)
    {
        await _instrumentsLock.WaitAsync(ct);
        try
        {
            if (_instruments is { } cached && _time.GetUtcNow() < cached.ExpiresAt)
                return cached.Items;

            var json = await GetAsync("/api/v3/exchangeInfo", ct);
            var items = BinanceParsers.ParseExchangeInfo(json);
            _instruments = (items, _time.GetUtcNow() + InstrumentsTtl);
            return items;
        }
        finally
        {
            _instrumentsLock.Release();
        }
    }

    public Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, CandleInterval interval, int limit, CancellationToken ct) =>
        GetKlinesAsync(symbol, BinanceIntervalMap.ToBinance(interval), limit, ct);

    public Task<IReadOnlyList<Candle>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct)
    {
        var (interval, limit) = BinanceIntervalMap.ForHistory(range);
        return GetKlinesAsync(symbol, interval, limit, ct);
    }

    public async IAsyncEnumerable<Candle> StreamCandlesAsync(
        string symbol, CandleInterval interval, [EnumeratorCancellation] CancellationToken ct)
    {
        var uri = new Uri($"{_options.WsBaseUrl.TrimEnd('/')}/ws/{symbol.ToLowerInvariant()}@kline_{BinanceIntervalMap.ToBinance(interval)}");
        var delay = InitialReconnectDelay;

        while (!ct.IsCancellationRequested)
        {
            WebSocket? socket = null;
            try
            {
                socket = await _connect(uri, ct);
                _log.LogInformation("Binance stream opened: {Uri}", uri);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _log.LogWarning(ex, "Binance stream connect failed: {Uri}", uri);
            }
            catch (OperationCanceledException)
            {
                yield break;
            }

            if (socket is not null)
            {
                using (socket)
                {
                    while (true)
                    {
                        string? message;
                        try
                        {
                            message = await ReceiveTextAsync(socket, ct);
                        }
                        catch (OperationCanceledException) when (ct.IsCancellationRequested)
                        {
                            _log.LogInformation("Binance stream closed: {Uri}", uri);
                            yield break;
                        }
                        catch (Exception ex)
                        {
                            _log.LogWarning(ex, "Binance stream dropped: {Uri}", uri);
                            break;
                        }

                        if (message is null)
                        {
                            _log.LogWarning("Binance stream closed by server: {Uri}", uri);
                            break;
                        }

                        Candle candle;
                        try
                        {
                            candle = BinanceParsers.ParseKlineEvent(message);
                        }
                        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
                        {
                            _log.LogWarning(ex, "Ignoring unexpected Binance message: {Message}", message);
                            continue;
                        }

                        delay = InitialReconnectDelay;
                        yield return candle;
                    }
                }
            }

            try
            {
                await Task.Delay(delay, _time, ct);
            }
            catch (OperationCanceledException)
            {
                yield break;
            }

            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxReconnectDelay.Ticks));
        }
    }

    private static async Task<WebSocket> ConnectClientWebSocketAsync(Uri uri, CancellationToken ct)
    {
        var socket = new ClientWebSocket();
        try
        {
            await socket.ConnectAsync(uri, ct);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Reads one complete text message; returns null when the server closes the socket.</summary>
    private static async Task<string?> ReceiveTextAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close)
                return null;

            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
                return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
        }
    }

    private async Task<IReadOnlyList<Candle>> GetKlinesAsync(string symbol, string interval, int limit, CancellationToken ct)
    {
        var path = $"/api/v3/klines?symbol={Uri.EscapeDataString(symbol)}&interval={interval}&limit={limit}";
        var json = await GetAsync(path, ct, symbol);
        return BinanceParsers.ParseKlines(json, _time.GetUtcNow());
    }

    private async Task<string> GetAsync(string pathAndQuery, CancellationToken ct, string? symbol = null)
    {
        var uri = new Uri(_options.RestBaseUrl.TrimEnd('/') + pathAndQuery);
        HttpResponseMessage response;
        try
        {
            response = await _http.GetAsync(uri, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            _log.LogWarning(ex, "Binance request failed: {Uri}", uri);
            throw new MarketDataUnavailableException("Binance is unavailable.", ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode)
                return body;

            if (symbol is not null && response.StatusCode == HttpStatusCode.BadRequest && ErrorCode(body) == InvalidSymbolCode)
                throw new InstrumentNotFoundException(symbol);

            _log.LogWarning("Binance returned {Status} for {Uri}: {Body}", (int)response.StatusCode, uri, body);
            throw new MarketDataUnavailableException($"Binance returned HTTP {(int)response.StatusCode}.");
        }
    }

    private static int? ErrorCode(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("code", out var code) ? code.GetInt32() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
