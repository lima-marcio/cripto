namespace Cripto.Api.Domain;

public sealed record Instrument(string Symbol, string BaseAsset, string QuoteAsset);
