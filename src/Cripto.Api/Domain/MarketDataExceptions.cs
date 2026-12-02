namespace Cripto.Api.Domain;

public sealed class InstrumentNotFoundException(string symbol)
    : Exception($"Instrument '{symbol}' not found.")
{
    public string Symbol { get; } = symbol;
}

public sealed class MarketDataUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);

public sealed class IntervalNotSupportedException(CandleInterval interval)
    : Exception($"Interval '{interval}' is not supported by the market data provider.")
{
    public CandleInterval Interval { get; } = interval;
}
