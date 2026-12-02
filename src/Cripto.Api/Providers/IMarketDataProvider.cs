using Cripto.Api.Domain;

namespace Cripto.Api.Providers;

public interface IMarketDataProvider
{
    IReadOnlySet<CandleInterval> SupportedIntervals { get; }

    Task<IReadOnlyList<Instrument>> GetInstrumentsAsync(CancellationToken ct);

    Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, CandleInterval interval, int limit, CancellationToken ct);

    Task<IReadOnlyList<Candle>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct);

    IAsyncEnumerable<Candle> StreamCandlesAsync(string symbol, CandleInterval interval, CancellationToken ct);
}
