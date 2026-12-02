namespace Cripto.Api.Providers.Binance;

public sealed class BinanceOptions
{
    public const string Section = "Binance";

    public string RestBaseUrl { get; set; } = "https://api.binance.com";

    public string WsBaseUrl { get; set; } = "wss://stream.binance.com:9443";
}
