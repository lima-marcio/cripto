using Cripto.Api.Domain;
using Cripto.Api.Providers;

namespace Cripto.Api.Endpoints;

public static class MarketEndpoints
{
    public const int DefaultLimit = 500;
    public const int MaxLimit = 1000;

    public static IEndpointRouteBuilder MapMarketEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/instruments", (IMarketDataProvider provider, CancellationToken ct) =>
            Execute(async () => Results.Ok(await provider.GetInstrumentsAsync(ct))));

        api.MapGet("/intervals", (IMarketDataProvider provider) =>
            Results.Ok(IntervalCatalog.All.Select(i =>
                new IntervalInfo(i.Id, i.Label, provider.SupportedIntervals.Contains(i.Id)))));

        api.MapGet("/candles", (string symbol, CandleInterval interval, int? limit, IMarketDataProvider provider, CancellationToken ct) =>
        {
            var take = limit ?? DefaultLimit;
            if (string.IsNullOrWhiteSpace(symbol))
                return Task.FromResult(BadRequest("Symbol is required."));
            if (take is < 1 or > MaxLimit)
                return Task.FromResult(BadRequest($"Limit must be between 1 and {MaxLimit}."));
            if (!provider.SupportedIntervals.Contains(interval))
                return Task.FromResult(BadRequest($"Interval '{interval}' is not supported."));

            return Execute(async () =>
                Results.Ok(await provider.GetCandlesAsync(Normalize(symbol), interval, take, ct)));
        });

        api.MapGet("/history", (string symbol, HistoryRange range, IMarketDataProvider provider, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(symbol))
                return Task.FromResult(BadRequest("Symbol is required."));

            return Execute(async () =>
                Results.Ok(await provider.GetHistoryAsync(Normalize(symbol), range, ct)));
        });

        return app;
    }

    public static string Normalize(string symbol) => symbol.Trim().ToUpperInvariant();

    private static IResult BadRequest(string detail) =>
        Results.Problem(detail, statusCode: StatusCodes.Status400BadRequest);

    private static async Task<IResult> Execute(Func<Task<IResult>> action)
    {
        try
        {
            return await action();
        }
        catch (InstrumentNotFoundException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (IntervalNotSupportedException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (MarketDataUnavailableException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private sealed record IntervalInfo(CandleInterval Id, string Label, bool Supported);
}
