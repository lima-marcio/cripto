using System.Net.WebSockets;
using System.Text;

namespace Cripto.Api.Tests.Fakes;

/// <summary>Delivers queued text messages, then either fails or waits until cancelled.</summary>
public sealed class FakeWebSocket(IEnumerable<string> messages, bool failAfterMessages) : WebSocket
{
    private readonly Queue<byte[]> _messages = new(messages.Select(Encoding.UTF8.GetBytes));

    public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
    {
        if (_messages.TryDequeue(out var message))
        {
            message.CopyTo(buffer.Array!, buffer.Offset);
            return new WebSocketReceiveResult(message.Length, WebSocketMessageType.Text, endOfMessage: true);
        }

        if (failAfterMessages)
            throw new WebSocketException("connection reset");

        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new OperationCanceledException(cancellationToken);
    }

    public override WebSocketCloseStatus? CloseStatus => null;
    public override string? CloseStatusDescription => null;
    public override WebSocketState State => WebSocketState.Open;
    public override string? SubProtocol => null;
    public override void Abort() { }
    public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
    public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
    public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken) => Task.CompletedTask;
    public override void Dispose() { }
}
