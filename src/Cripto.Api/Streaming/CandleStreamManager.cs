using Cripto.Api.Domain;
using Cripto.Api.Endpoints;
using Cripto.Api.Providers;
using Microsoft.AspNetCore.SignalR;

namespace Cripto.Api.Streaming;

public sealed record CandleUpdate(string Symbol, CandleInterval Interval, Candle Candle);

/// <summary>
/// Keeps one provider stream per symbol+interval, shared by every connection subscribed to it,
/// and stops the stream when the last subscriber leaves.
/// </summary>
public sealed class CandleStreamManager(
    IMarketDataProvider provider,
    IHubContext<MarketHub> hub,
    ILogger<CandleStreamManager> log)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Subscription> _subscriptions = [];
    private readonly Dictionary<string, HashSet<string>> _keysByConnection = [];

    public int ActiveStreamCount
    {
        get { lock (_gate) return _subscriptions.Count; }
    }

    public static string GroupName(string symbol, CandleInterval interval) => $"{symbol}|{interval}";

    public async Task SubscribeAsync(string connectionId, string symbol, CandleInterval interval)
    {
        if (!provider.SupportedIntervals.Contains(interval))
            throw new IntervalNotSupportedException(interval);

        symbol = MarketEndpoints.Normalize(symbol);
        var key = GroupName(symbol, interval);
        await hub.Groups.AddToGroupAsync(connectionId, key);

        lock (_gate)
        {
            if (!_keysByConnection.TryGetValue(connectionId, out var keys))
                _keysByConnection[connectionId] = keys = [];
            keys.Add(key);

            if (!_subscriptions.TryGetValue(key, out var subscription))
            {
                subscription = new Subscription(symbol, interval);
                _subscriptions[key] = subscription;
                subscription.Pump = Task.Run(() => PumpAsync(key, subscription));
            }

            subscription.Connections.Add(connectionId);
        }
    }

    public async Task UnsubscribeAsync(string connectionId, string symbol, CandleInterval interval)
    {
        var key = GroupName(MarketEndpoints.Normalize(symbol), interval);
        await hub.Groups.RemoveFromGroupAsync(connectionId, key);

        lock (_gate)
        {
            if (_keysByConnection.TryGetValue(connectionId, out var keys))
            {
                keys.Remove(key);
                if (keys.Count == 0)
                    _keysByConnection.Remove(connectionId);
            }

            Release(connectionId, key);
        }
    }

    /// <summary>Called when a connection goes away; SignalR removes it from its groups itself.</summary>
    public Task DisconnectAsync(string connectionId)
    {
        lock (_gate)
        {
            if (_keysByConnection.Remove(connectionId, out var keys))
            {
                foreach (var key in keys)
                    Release(connectionId, key);
            }
        }

        return Task.CompletedTask;
    }

    // Must be called under _gate.
    private void Release(string connectionId, string key)
    {
        if (!_subscriptions.TryGetValue(key, out var subscription))
            return;

        subscription.Connections.Remove(connectionId);
        if (subscription.Connections.Count > 0)
            return;

        _subscriptions.Remove(key);
        subscription.Cancellation.Cancel();
    }

    private async Task PumpAsync(string key, Subscription subscription)
    {
        var ct = subscription.Cancellation.Token;
        log.LogInformation("Live stream started: {Key}", key);
        try
        {
            await foreach (var candle in provider.StreamCandlesAsync(subscription.Symbol, subscription.Interval, ct))
            {
                await hub.Clients.Group(key).SendAsync(
                    "candle", new CandleUpdate(subscription.Symbol, subscription.Interval, candle), ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Live stream failed: {Key}", key);
        }
        finally
        {
            lock (_gate)
            {
                // A stream that ended on its own must not stay registered, or new
                // subscribers would join a stream that never sends anything.
                if (_subscriptions.TryGetValue(key, out var registered) && ReferenceEquals(registered, subscription))
                    _subscriptions.Remove(key);
                subscription.Cancellation.Dispose();
            }

            log.LogInformation("Live stream stopped: {Key}", key);
        }
    }

    private sealed class Subscription(string symbol, CandleInterval interval)
    {
        public string Symbol { get; } = symbol;
        public CandleInterval Interval { get; } = interval;
        public HashSet<string> Connections { get; } = [];
        public CancellationTokenSource Cancellation { get; } = new();
        public Task? Pump { get; set; }
    }
}
