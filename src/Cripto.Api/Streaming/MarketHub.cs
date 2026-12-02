using Cripto.Api.Domain;
using Microsoft.AspNetCore.SignalR;

namespace Cripto.Api.Streaming;

public sealed class MarketHub(CandleStreamManager streams) : Hub
{
    public async Task Subscribe(string symbol, CandleInterval interval)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            throw new HubException("Symbol is required.");

        try
        {
            await streams.SubscribeAsync(Context.ConnectionId, symbol, interval);
        }
        catch (IntervalNotSupportedException ex)
        {
            throw new HubException(ex.Message);
        }
    }

    public Task Unsubscribe(string symbol, CandleInterval interval) =>
        string.IsNullOrWhiteSpace(symbol)
            ? Task.CompletedTask
            : streams.UnsubscribeAsync(Context.ConnectionId, symbol, interval);

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await streams.DisconnectAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
