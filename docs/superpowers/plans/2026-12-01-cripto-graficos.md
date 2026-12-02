# Cripto Gráficos Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Aplicação web que lista os pares da Binance, mostra a evolução de preço (linha) e candles com tempo configurável, com atualização ao vivo dos candles.

**Architecture:** Backend ASP.NET Core minimal API (.NET 10) expõe um modelo próprio (`Instrument`, `Candle`, `CandleInterval`, `HistoryRange`) e esconde a Binance atrás de `IMarketDataProvider`. Tempo real via SignalR: o backend mantém uma única conexão WebSocket com a Binance por símbolo+tempo, compartilhada entre clientes. Frontend React + Vite + TypeScript com Lightweight Charts, falando só com o backend (proxy do Vite em dev).

**Tech Stack:** .NET 10 (SDK 10.0.301), ASP.NET Core minimal API, SignalR, xUnit, Microsoft.AspNetCore.Mvc.Testing; Node 22, React, Vite, TypeScript, `lightweight-charts` ^5, `@microsoft/signalr`.

**Spec:** `docs/superpowers/specs/2026-12-01-cripto-graficos-design.md`

## Global Constraints

- Nada específico da Binance (strings `"1m"`, arrays de klines, códigos de erro) fora de `src/Cripto.Api/Providers/Binance/`.
- Frontend nunca chama a Binance; só `/api/*` e `/hubs/market`.
- `CandleInterval`: `S30, M1, M2, M3, M5, M10, M15, M30, M45, H1` (nesta ordem). Suportados pela Binance agora: `M1, M3, M5, M15, M30, H1`.
- Rótulos de tela: `30s, 1m, 2m, 3m, 5m, 10m, 15m, 30m, 45m, 1h`.
- Enums serializados como string no JSON (`JsonStringEnumConverter`), propriedades em camelCase.
- Lista de pares: só `status == "TRADING"`, cache em memória por 1 hora.
- Candles: padrão `limit=500`; aceitos 1..1000, fora disso `400`.
- Histórico (`HistoryRange`): `Day1` → 5m × 288; `Week1` → 1h × 168; `Month1` → 4h × 180; `Year1` → 1d × 365.
- Erros: intervalo não suportado → `400`; símbolo inexistente → `404`; falha da Binance → `502`.
- Padrões da tela: par `BTCUSDT`, tempo `M1`, período `Day1`. Horários no fuso do navegador.
- Sem login, sem banco, sem indicadores, sem montagem de 30s/2m/10m/45m.
- **Commits:** o usuário não quer commits sem pedido explícito. Os passos "Commit" só são executados após autorização dele; até lá, pular.

## Review Focus

1. **Trocar par ou tempo com candles ao vivo chegando** — a tela não pode misturar candles do par/tempo anterior (Lightweight Charts lança erro se `update` recebe tempo menor que o último). Teste: Task 6, mensagens do hub carregam `symbol`/`interval` e o frontend descarta as que não batem (verificação manual na Task 8).
2. **Fechar a aba sem `Unsubscribe`** — a conexão com a Binance deve ser liberada quando o último cliente sai. Teste: Task 6, `Disconnect_releases_all_subscriptions_of_connection`.
3. **Símbolo em minúsculas (`btcusdt`)** — deve funcionar igual a `BTCUSDT`. Teste: Task 4, `Candles_normalizes_symbol_to_upper`.
4. **`limit` fora de 1..1000** — `400`, não repassar à Binance. Teste: Task 4, `Candles_rejects_limit_out_of_range`.
5. **Queda do WebSocket da Binance** — reconectar com espera crescente sem derrubar a assinatura dos clientes. Teste: Task 5, `Stream_reconnects_after_socket_failure`.

---

## File Structure

```
cripto/
  .gitignore
  Cripto.slnx
  src/Cripto.Api/
    Program.cs                         composição, JSON, SignalR, endpoints
    appsettings.json                   Binance:RestBaseUrl, Binance:WsBaseUrl
    Domain/Instrument.cs               record Instrument
    Domain/Candle.cs                   record Candle
    Domain/CandleInterval.cs           enum + IntervalCatalog (rótulos)
    Domain/HistoryRange.cs             enum
    Domain/MarketDataExceptions.cs     InstrumentNotFound / MarketDataUnavailable / IntervalNotSupported
    Providers/IMarketDataProvider.cs
    Providers/Binance/BinanceOptions.cs
    Providers/Binance/BinanceIntervalMap.cs
    Providers/Binance/BinanceParsers.cs        exchangeInfo, klines, evento kline WS
    Providers/Binance/BinanceMarketDataProvider.cs
    Endpoints/MarketEndpoints.cs
    Streaming/CandleStreamManager.cs   assinaturas compartilhadas + ref count
    Streaming/MarketHub.cs
  tests/Cripto.Api.Tests/
    Domain/IntervalCatalogTests.cs
    Providers/Binance/BinanceIntervalMapTests.cs
    Providers/Binance/BinanceParsersTests.cs
    Providers/Binance/BinanceMarketDataProviderTests.cs
    Endpoints/MarketEndpointsTests.cs
    Streaming/CandleStreamManagerTests.cs
    Fakes/FakeMarketDataProvider.cs
    Fakes/StubHttpHandler.cs
  web/
    vite.config.ts                     proxy /api e /hubs → http://localhost:5080
    src/api/types.ts, src/api/client.ts, src/api/hub.ts
    src/components/SymbolPicker.tsx
    src/components/PriceHistoryChart.tsx
    src/components/CandleChart.tsx
    src/App.tsx
```

---

### Task 1: Scaffold e modelo de domínio

**Files:**
- Create: `.gitignore` (padrão .NET + `node_modules/`, `web/dist/`), `Cripto.slnx`, projeto `src/Cripto.Api`, projeto `tests/Cripto.Api.Tests`, todos os arquivos de `Domain/`, `Providers/IMarketDataProvider.cs`
- Test: `tests/Cripto.Api.Tests/Domain/IntervalCatalogTests.cs`

**Interfaces:**
- Produces:
  - `record Instrument(string Symbol, string BaseAsset, string QuoteAsset)`
  - `record Candle(DateTimeOffset OpenTime, decimal Open, decimal High, decimal Low, decimal Close, decimal Volume, bool IsClosed)`
  - `enum CandleInterval { S30, M1, M2, M3, M5, M10, M15, M30, M45, H1 }`
  - `enum HistoryRange { Day1, Week1, Month1, Year1 }`
  - `static class IntervalCatalog { static IReadOnlyList<(CandleInterval Id, string Label)> All { get; } }`
  - `InstrumentNotFoundException(string symbol)`, `MarketDataUnavailableException(string message, Exception? inner = null)`, `IntervalNotSupportedException(CandleInterval interval)`
  - `IMarketDataProvider` com: `IReadOnlySet<CandleInterval> SupportedIntervals`, `Task<IReadOnlyList<Instrument>> GetInstrumentsAsync(CancellationToken ct)`, `Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, CandleInterval interval, int limit, CancellationToken ct)`, `Task<IReadOnlyList<Candle>> GetHistoryAsync(string symbol, HistoryRange range, CancellationToken ct)`, `IAsyncEnumerable<Candle> StreamCandlesAsync(string symbol, CandleInterval interval, CancellationToken ct)`

- [ ] **Step 1: Criar solução e projetos**

Run:
```powershell
dotnet new sln -n Cripto
dotnet new web -o src/Cripto.Api -f net10.0
dotnet new xunit -o tests/Cripto.Api.Tests -f net10.0
dotnet sln add src/Cripto.Api tests/Cripto.Api.Tests
dotnet add tests/Cripto.Api.Tests reference src/Cripto.Api
dotnet add tests/Cripto.Api.Tests package Microsoft.AspNetCore.Mvc.Testing
```
Adicionar `public partial class Program;` no fim de `Program.cs` (para `WebApplicationFactory`). Fixar a porta HTTP `5080` em `Properties/launchSettings.json`.

- [ ] **Step 2: Escrever teste que falha**

```csharp
[Fact]
public void All_lists_ten_intervals_in_order_with_labels()
{
    Assert.Equal(
        new[] { "30s", "1m", "2m", "3m", "5m", "10m", "15m", "30m", "45m", "1h" },
        IntervalCatalog.All.Select(i => i.Label));
    Assert.Equal(Enum.GetValues<CandleInterval>(), IntervalCatalog.All.Select(i => i.Id));
}
```

- [ ] **Step 3: Rodar e ver falhar** — `dotnet test` → erro de compilação (`IntervalCatalog` não existe).

- [ ] **Step 4: Implementar os tipos de Domain e a interface** conforme o bloco Interfaces.

- [ ] **Step 5: Rodar** — `dotnet test` → PASS.

- [ ] **Step 6: Commit** (só com autorização)

```powershell
git add .
git commit -m "chore: scaffold solution and add market domain model"
```

---

### Task 2: Tradução e parsing da Binance

**Files:**
- Create: `src/Cripto.Api/Providers/Binance/BinanceIntervalMap.cs`, `src/Cripto.Api/Providers/Binance/BinanceParsers.cs`
- Test: `tests/Cripto.Api.Tests/Providers/Binance/BinanceIntervalMapTests.cs`, `.../BinanceParsersTests.cs`

**Interfaces:**
- Consumes: tipos de Domain (Task 1)
- Produces:
  - `static class BinanceIntervalMap`: `IReadOnlySet<CandleInterval> Supported`; `string ToBinance(CandleInterval i)` (lança `IntervalNotSupportedException` se não suportado); `(string Interval, int Limit) ForHistory(HistoryRange r)`
  - `static class BinanceParsers`: `IReadOnlyList<Instrument> ParseExchangeInfo(string json)`; `IReadOnlyList<Candle> ParseKlines(string json, DateTimeOffset now)`; `Candle ParseKlineEvent(string json)`

- [ ] **Step 1: Escrever testes que falham**

```csharp
[Theory]
[InlineData(CandleInterval.M1, "1m")] [InlineData(CandleInterval.M3, "3m")]
[InlineData(CandleInterval.M5, "5m")] [InlineData(CandleInterval.M15, "15m")]
[InlineData(CandleInterval.M30, "30m")] [InlineData(CandleInterval.H1, "1h")]
public void ToBinance_maps_supported(CandleInterval i, string expected) => Assert.Equal(expected, BinanceIntervalMap.ToBinance(i));

[Theory]
[InlineData(CandleInterval.S30)] [InlineData(CandleInterval.M2)] [InlineData(CandleInterval.M10)] [InlineData(CandleInterval.M45)]
public void ToBinance_throws_for_unsupported(CandleInterval i) => Assert.Throws<IntervalNotSupportedException>(() => BinanceIntervalMap.ToBinance(i));

[Theory]
[InlineData(HistoryRange.Day1, "5m", 288)] [InlineData(HistoryRange.Week1, "1h", 168)]
[InlineData(HistoryRange.Month1, "4h", 180)] [InlineData(HistoryRange.Year1, "1d", 365)]
public void ForHistory_maps_range(HistoryRange r, string interval, int limit) => Assert.Equal((interval, limit), BinanceIntervalMap.ForHistory(r));
```

```csharp
[Fact]
public void ParseExchangeInfo_keeps_only_trading()
{
    var json = """{"symbols":[{"symbol":"BTCUSDT","status":"TRADING","baseAsset":"BTC","quoteAsset":"USDT"},{"symbol":"OLDBTC","status":"BREAK","baseAsset":"OLD","quoteAsset":"BTC"}]}""";
    Assert.Equal(new[] { new Instrument("BTCUSDT", "BTC", "USDT") }, BinanceParsers.ParseExchangeInfo(json));
}

[Fact]
public void ParseKlines_reads_array_and_marks_open_candle()
{
    // [openTime, open, high, low, close, volume, closeTime, ...]
    var json = """[[1700000000000,"1.0","2.0","0.5","1.5","10.0",1700000059999,"0",1,"0","0","0"],[1700000060000,"1.5","1.6","1.4","1.55","3.0",1700000119999,"0",1,"0","0","0"]]""";
    var now = DateTimeOffset.FromUnixTimeMilliseconds(1700000090000);
    var c = BinanceParsers.ParseKlines(json, now);
    Assert.Equal(new Candle(DateTimeOffset.FromUnixTimeMilliseconds(1700000000000), 1.0m, 2.0m, 0.5m, 1.5m, 10.0m, true), c[0]);
    Assert.False(c[1].IsClosed);
}

[Fact]
public void ParseKlineEvent_reads_k_object()
{
    var json = """{"e":"kline","s":"BTCUSDT","k":{"t":1700000000000,"o":"1.0","h":"2.0","l":"0.5","c":"1.5","v":"10.0","x":false,"i":"1m"}}""";
    Assert.Equal(new Candle(DateTimeOffset.FromUnixTimeMilliseconds(1700000000000), 1.0m, 2.0m, 0.5m, 1.5m, 10.0m, false), BinanceParsers.ParseKlineEvent(json));
}
```

- [ ] **Step 2: Rodar e ver falhar** — `dotnet test` → erro de compilação.
- [ ] **Step 3: Implementar** com `System.Text.Json` (`JsonDocument`); decimais lidos com `CultureInfo.InvariantCulture`. `IsClosed` dos klines REST = `closeTime < now`.
- [ ] **Step 4: Rodar** — `dotnet test` → PASS.
- [ ] **Step 5: Commit** (só com autorização) — `feat: add binance interval mapping and parsers`

---

### Task 3: Provedor Binance (REST)

**Files:**
- Create: `src/Cripto.Api/Providers/Binance/BinanceOptions.cs`, `.../BinanceMarketDataProvider.cs`, `tests/Cripto.Api.Tests/Fakes/StubHttpHandler.cs`
- Modify: `src/Cripto.Api/appsettings.json` (seção `Binance`: `RestBaseUrl = "https://api.binance.com"`, `WsBaseUrl = "wss://stream.binance.com:9443"`)
- Test: `tests/Cripto.Api.Tests/Providers/Binance/BinanceMarketDataProviderTests.cs`

**Interfaces:**
- Consumes: `BinanceIntervalMap`, `BinanceParsers` (Task 2)
- Produces: `BinanceMarketDataProvider(HttpClient http, IMemoryCache cache, TimeProvider time, IOptions<BinanceOptions> options, ILogger<BinanceMarketDataProvider> log) : IMarketDataProvider` (stream fica `NotImplementedException` até a Task 5); `StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)` que registra as requisições recebidas.

- [ ] **Step 1: Escrever testes que falham**
  - `GetInstruments_caches_for_one_hour`: duas chamadas → 1 requisição; avançando `FakeTimeProvider` 61 min (pacote `Microsoft.Extensions.TimeProvider.Testing`) → 2 requisições.
  - `GetCandles_calls_klines_with_binance_interval`: URL requisitada = `/api/v3/klines?symbol=BTCUSDT&interval=5m&limit=500`.
  - `GetHistory_uses_range_mapping`: `Week1` → `interval=1h&limit=168`.
  - `GetCandles_unknown_symbol_throws_InstrumentNotFound`: resposta 400 com `{"code":-1121,"msg":"Invalid symbol."}` → `InstrumentNotFoundException`.
  - `GetCandles_binance_failure_throws_Unavailable`: resposta 500, ou `HttpRequestException` → `MarketDataUnavailableException`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.** Cache via `IMemoryCache` com expiração absoluta de 1 h calculada pelo `TimeProvider`.
- [ ] **Step 4: Rodar** — PASS.
- [ ] **Step 5: Commit** (só com autorização) — `feat: add binance rest market data provider`

---

### Task 4: Endpoints HTTP

**Files:**
- Create: `src/Cripto.Api/Endpoints/MarketEndpoints.cs`, `tests/Cripto.Api.Tests/Fakes/FakeMarketDataProvider.cs`
- Modify: `src/Cripto.Api/Program.cs` (registrar provider, `HttpClient`, `MemoryCache`, `TimeProvider.System`, JSON com `JsonStringEnumConverter`, `app.MapMarketEndpoints()`)
- Test: `tests/Cripto.Api.Tests/Endpoints/MarketEndpointsTests.cs`

**Interfaces:**
- Consumes: `IMarketDataProvider`, `IntervalCatalog`, exceções de Domain
- Produces (contrato consumido pelo frontend, Task 7):
  - `GET /api/instruments` → `[{ symbol, baseAsset, quoteAsset }]`
  - `GET /api/intervals` → `[{ id: "M1", label: "1m", supported: true }]` na ordem de `IntervalCatalog.All`
  - `GET /api/candles?symbol=&interval=&limit=500` → `[{ openTime (ISO-8601), open, high, low, close, volume, isClosed }]`
  - `GET /api/history?symbol=&range=Day1` → mesmo formato de candle
  - Erros: `400`/`404`/`502` como `ProblemDetails`
- `FakeMarketDataProvider`: `SupportedIntervals` configurável, retorna listas fixas, pode ser configurado para lançar uma exceção, registra o último símbolo recebido.

- [ ] **Step 1: Escrever testes que falham** (com `WebApplicationFactory<Program>` substituindo `IMarketDataProvider` pelo fake)
  - `Intervals_returns_ten_with_supported_flag`: 10 itens; `M2` com `supported == false`; `M5` com `supported == true`.
  - `Candles_returns_400_for_unsupported_interval`: `interval=M10` → 400.
  - `Candles_rejects_limit_out_of_range`: `limit=0` e `limit=1001` → 400.
  - `Candles_normalizes_symbol_to_upper`: `symbol=btcusdt` → fake recebe `BTCUSDT`.
  - `Candles_returns_404_when_instrument_not_found`: o fake lança `InstrumentNotFoundException` → 404.
  - `Candles_returns_502_when_provider_unavailable`: o fake lança `MarketDataUnavailableException` → 502.
  - `History_returns_candles_for_range`: `range=Week1` → 200 com o JSON do fake.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.** A checagem de intervalo suportado usa `provider.SupportedIntervals` (não o mapa da Binance).
- [ ] **Step 4: Rodar** — PASS.
- [ ] **Step 5: Commit** (só com autorização) — `feat: expose market data http endpoints`

---

### Task 5: Stream de candles da Binance (WebSocket)

**Files:**
- Modify: `src/Cripto.Api/Providers/Binance/BinanceMarketDataProvider.cs`
- Test: `tests/Cripto.Api.Tests/Providers/Binance/BinanceMarketDataProviderTests.cs`

**Interfaces:**
- Consumes: `BinanceParsers.ParseKlineEvent`
- Produces: `StreamCandlesAsync` real. Para permitir teste, o provider recebe `Func<Uri, CancellationToken, Task<WebSocket>> connect` (o padrão conecta um `ClientWebSocket`), injetado por um construtor adicional `internal` + `InternalsVisibleTo("Cripto.Api.Tests")`.

- [ ] **Step 1: Escrever testes que falham**
  - `Stream_connects_to_kline_url`: URI usada = `wss://stream.binance.com:9443/ws/btcusdt@kline_1m`.
  - `Stream_yields_parsed_candles`: um WebSocket falso entrega 2 mensagens → 2 `Candle`.
  - `Stream_reconnects_after_socket_failure`: a 1ª conexão falha depois de 1 mensagem; a 2ª entrega mais 1 → o stream produz 2 candles sem lançar exceção.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.** Reconexão com espera crescente de 1, 2, 4, 8… até 30 s (máximo), usando `TimeProvider` para o atraso (o teste usa `FakeTimeProvider` e avança o tempo). Zera a espera após uma mensagem recebida. Termina sem erro ao cancelar o token. Registra cada falha no log.
- [ ] **Step 4: Rodar** — PASS.
- [ ] **Step 5: Commit** (só com autorização) — `feat: stream binance klines over websocket with reconnect`

---

### Task 6: Hub SignalR com assinaturas compartilhadas

**Files:**
- Create: `src/Cripto.Api/Streaming/CandleStreamManager.cs`, `src/Cripto.Api/Streaming/MarketHub.cs`
- Modify: `src/Cripto.Api/Program.cs` (`AddSignalR()` com `JsonStringEnumConverter`, `AddSingleton<CandleStreamManager>`, `MapHub<MarketHub>("/hubs/market")`)
- Test: `tests/Cripto.Api.Tests/Streaming/CandleStreamManagerTests.cs`

**Interfaces:**
- Consumes: `IMarketDataProvider.StreamCandlesAsync`, `SupportedIntervals`
- Produces:
  - Mensagem para o cliente: evento `"candle"` com payload `CandleUpdate(string Symbol, CandleInterval Interval, Candle Candle)`
  - `MarketHub`: `Task Subscribe(string symbol, CandleInterval interval)`, `Task Unsubscribe(string symbol, CandleInterval interval)`; símbolo normalizado para maiúsculas; intervalo não suportado → `HubException`.
  - `CandleStreamManager(IMarketDataProvider provider, IHubContext<MarketHub> hub, ILogger<CandleStreamManager> log)`: `Task SubscribeAsync(string connectionId, string symbol, CandleInterval interval)`, `Task UnsubscribeAsync(string connectionId, string symbol, CandleInterval interval)`, `Task DisconnectAsync(string connectionId)`, `int ActiveStreamCount { get; }`. O grupo SignalR se chama `"{symbol}|{interval}"`; um stream por grupo, cancelado quando o último assinante sai. `MarketHub.OnDisconnectedAsync` chama `DisconnectAsync`.

- [ ] **Step 1: Escrever testes que falham** (com `FakeMarketDataProvider` cujo stream fica aberto até ser cancelado e registra quantos streams foram abertos e cancelados; `IHubContext` falso)
  - `Two_subscribers_share_one_stream`: 2 conexões em `BTCUSDT|M1` → 1 stream aberto.
  - `Last_unsubscribe_cancels_stream`: as duas saem → o stream foi cancelado e `ActiveStreamCount == 0`.
  - `Disconnect_releases_all_subscriptions_of_connection`: uma conexão assina 2 pares e desconecta → 0 streams.
  - `Candles_are_broadcast_to_group_with_symbol_and_interval`: o fake emite 1 candle → `SendAsync("candle", CandleUpdate("BTCUSDT", M1, c))` no grupo `BTCUSDT|M1`.
  - `Subscribe_rejects_unsupported_interval`: `M45` → `HubException`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.** O estado fica protegido por lock (ou `SemaphoreSlim`); cada stream roda em uma `Task` com seu `CancellationTokenSource`.
- [ ] **Step 4: Rodar** — `dotnet test` → PASS (toda a suíte).
- [ ] **Step 5: Commit** (só com autorização) — `feat: share live candle streams through signalr hub`

---

### Task 7: Frontend

**Files:**
- Create: projeto `web/` (Vite React TS), `web/vite.config.ts`, `web/src/api/types.ts`, `web/src/api/client.ts`, `web/src/api/hub.ts`, `web/src/components/SymbolPicker.tsx`, `web/src/components/PriceHistoryChart.tsx`, `web/src/components/CandleChart.tsx`, `web/src/App.tsx`

**Interfaces:**
- Consumes: contrato HTTP da Task 4 e o hub da Task 6
- Produces:
  - `types.ts`: `Instrument`, `IntervalInfo { id: string; label: string; supported: boolean }`, `Candle` (com `openTime: string`), `CandleUpdate { symbol; interval; candle }`, `HistoryRange = 'Day1' | 'Week1' | 'Month1' | 'Year1'`
  - `client.ts`: `getInstruments()`, `getIntervals()`, `getCandles(symbol, interval, limit = 500)`, `getHistory(symbol, range)`; resposta não-ok → lança `Error` com o `detail`/`title` do ProblemDetails
  - `hub.ts`: `createMarketHub(onCandle: (u: CandleUpdate) => void)` → `{ start(), subscribe(symbol, interval), unsubscribe(symbol, interval) }`, com `withAutomaticReconnect()`; ao reconectar, refaz a assinatura atual

- [ ] **Step 1: Criar o projeto**

```powershell
npm create vite@latest web -- --template react-ts
cd web; npm install; npm install lightweight-charts@^5 @microsoft/signalr
```
`vite.config.ts`: proxy de `/api` e de `/hubs` (com `ws: true`) para `http://localhost:5080`.

- [ ] **Step 2: Camada de API** (`types.ts`, `client.ts`, `hub.ts`) conforme o bloco Interfaces.

- [ ] **Step 3: `SymbolPicker`** — campo de busca que filtra a lista por `symbol` ou `baseAsset` (sem diferenciar maiúsculas), mostrando no máximo 50 resultados; ao escolher, chama `onChange(symbol)`. Valor inicial: `BTCUSDT`.

- [ ] **Step 4: `PriceHistoryChart`** — props `symbol`; botões `1D 7D 30D 1A` → `Day1 Week1 Month1 Year1` (padrão `Day1`); `LineSeries` com `close`; recarrega ao trocar o par ou o período; em caso de erro, mostra um aviso dentro do card.

- [ ] **Step 5: `CandleChart`** — props `symbol`, `intervals: IntervalInfo[]`, `onLastPrice(price: number)`.
  - Botões na ordem de `intervals`. Os com `supported == false` ficam `disabled` com `title="em breve"`. Padrão: `M1`.
  - Ao trocar o par ou o tempo: `unsubscribe` do anterior → `setData` com `getCandles` → `subscribe` do novo.
  - Em `onCandle`: descarta a mensagem se `symbol`/`interval` forem diferentes dos atuais; senão `series.update(...)`, atualiza o volume e chama `onLastPrice(close)`.
  - Usa `CandlestickSeries` mais um `HistogramSeries` de volume em uma escala separada. Em caso de erro, mostra um aviso dentro do card.

- [ ] **Step 6: Fuso do navegador** — em ambos os gráficos, o tempo é convertido para segundos UNIX deslocados pelo offset local (`time = epochSec - new Date(ms).getTimezoneOffset() * 60`), porque o Lightweight Charts exibe tudo em UTC.

- [ ] **Step 7: `App`** — layout do spec: cabeçalho com `SymbolPicker` e "Último: {preço} {quoteAsset}" (formatado em `pt-BR`); abaixo, `PriceHistoryChart` e `CandleChart`.

- [ ] **Step 8: Verificar o build** — `cd web; npm run build` → termina sem erros de TypeScript.

- [ ] **Step 9: Commit** (só com autorização) — `feat(web): add symbol picker, price history and live candle charts`

---

### Task 8: Verificação ponta a ponta

- [ ] **Step 1:** `dotnet test` → toda a suíte PASS.
- [ ] **Step 2:** Subir o backend (`dotnet run --project src/Cripto.Api`) e o frontend (`cd web; npm run dev`); abrir `http://localhost:5173`.
- [ ] **Step 3:** Conferir no navegador:
  - a lista contém `BTCUSDT` e `ETHBRL`; buscar "eth" filtra a lista;
  - a linha muda ao alternar entre 1D, 7D, 30D e 1A;
  - os botões 30s, 2m, 10m e 45m estão desativados;
  - o último candle de 1m se move ao vivo e "Último" acompanha;
  - trocar rapidamente o par ou o tempo várias vezes não gera erro no console nem mistura candles;
  - fechar a aba → o log do backend mostra o stream encerrado.
- [ ] **Step 4:** Registrar os resultados para o usuário (o que passou e o que não passou).
