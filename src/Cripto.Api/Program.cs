using System.Text.Json.Serialization;
using Cripto.Api.Endpoints;
using Cripto.Api.Providers;
using Cripto.Api.Providers.Binance;
using Cripto.Api.Streaming;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<BinanceOptions>(builder.Configuration.GetSection(BinanceOptions.Section));
builder.Services.AddSingleton<IMarketDataProvider>(sp => new BinanceMarketDataProvider(
    // Singleton client; pooled connections are recycled so DNS changes are picked up.
    new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    {
        Timeout = TimeSpan.FromSeconds(15),
    },
    sp.GetRequiredService<TimeProvider>(),
    sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BinanceOptions>>(),
    sp.GetRequiredService<ILogger<BinanceMarketDataProvider>>()));

builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<CandleStreamManager>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapMarketEndpoints();
app.MapHub<MarketHub>("/hubs/market");

app.Run();

public partial class Program;
