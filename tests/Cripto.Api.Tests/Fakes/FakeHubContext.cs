using System.Collections.Concurrent;
using Cripto.Api.Streaming;
using Microsoft.AspNetCore.SignalR;

namespace Cripto.Api.Tests.Fakes;

public sealed record SentMessage(string Group, string Method, object?[] Args);

public sealed class FakeHubContext : IHubContext<MarketHub>, IHubClients, IGroupManager
{
    public ConcurrentQueue<SentMessage> Sent { get; } = new();

    public IHubClients Clients => this;
    public IGroupManager Groups => this;

    public IClientProxy Group(string groupName) => new Proxy(this, groupName);

    public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public IClientProxy All => throw new NotSupportedException();
    public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
    public IClientProxy Client(string connectionId) => throw new NotSupportedException();
    IClientProxy IHubClients<IClientProxy>.Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
    public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
    IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
    public IClientProxy User(string userId) => throw new NotSupportedException();
    public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();

    private sealed class Proxy(FakeHubContext owner, string group) : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            owner.Sent.Enqueue(new SentMessage(group, method, args));
            return Task.CompletedTask;
        }
    }
}
