using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Cripto.Api.Domain;
using Cripto.Api.Providers;

namespace Cripto.Api.Tests.Fakes;

public sealed class FakeMarketDataProvider : IMarketDataProvider
{
    private readonly Dictionary<string, Channel<Candle>> _streams = [];
    private int _opened;
    private int _cancelled;

    public static readonly Candle SampleCandle =
        new(DateTimeOffset.FromUnixTimeSeconds(1700000000), 1m, 2m, 0.5m, 1.5m, 10m, true);

    public IReadOnlySet<CandleInterval> SupportedIntervals { get; set; } =
        new HashSet<CandleInterval> { CandleInterval.M1, CandleInterval.M3, CandleInterval.M5, CandleInterval.M15, CandleInterval.M30, CandleInterval.H1 };

    public Exception? ThrowOnRequest { get; set; }
    public string? LastSymbol { get; private set; }
    public int? LastLimit { get; private set; }
    public HistoryRange? LastRange { get; private set; }

    public int StreamsOpened => Volatile.Read(ref _opened);
    public int StreamsCancelled => Volatile.Read(ref _cancelled);

    public Task<IReadOnlyList<Instrument>> GetInstrumentsAsync(CancellationToken ct) =>
        Respond<IReadOnlyList<Instrument>>([new Instrument("BTCUSDT", "BTC", "USDT")]);

    public Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, CandleInterval interval, int limit, CancellationToken ct)
    {
        LastSymbol = symbol;
        LastLimit = limit;
        return Respond<IReadOnlyList<Candle>>([SampleCandle]);
    }

    public Task<IReadOnlyList<Candle>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct)
    {
        LastSymbol = symbol;
        LastRange = range;
        return Respond<IReadOnlyList<Candle>>([SampleCandle]);
    }

    /// <summary>Emits a candle on the open stream for symbol+interval.</summary>
    public void Emit(string symbol, CandleInterval interval, Candle candle)
    {
        lock (_streams)
            _streams[Key(symbol, interval)].Writer.TryWrite(candle);
    }

    /// <summary>Ends the open stream for symbol+interval as if the provider closed it.</summary>
    public void Complete(string symbol, CandleInterval interval)
    {
        lock (_streams)
            _streams[Key(symbol, interval)].Writer.TryComplete();
    }

    public async IAsyncEnumerable<Candle> StreamCandlesAsync(
        string symbol, CandleInterval interval, [EnumeratorCancellation] CancellationToken ct)
    {
        var channel = Channel.CreateUnbounded<Candle>();
        lock (_streams)
            _streams[Key(symbol, interval)] = channel;
        Interlocked.Increment(ref _opened);
        try
        {
            while (true)
            {
                bool more;
                try
                {
                    more = await channel.Reader.WaitToReadAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    yield break;
                }

                if (!more)
                    yield break;

                while (channel.Reader.TryRead(out var candle))
                    yield return candle;
            }
        }
        finally
        {
            Interlocked.Increment(ref _cancelled);
        }
    }

    private Task<T> Respond<T>(T value) =>
        ThrowOnRequest is { } ex ? Task.FromException<T>(ex) : Task.FromResult(value);

    private static string Key(string symbol, CandleInterval interval) => $"{symbol}|{interval}";
}
