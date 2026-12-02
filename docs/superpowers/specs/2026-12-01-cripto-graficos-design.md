# Cripto Gráficos — Design

Data: 2026-12-01
Status: rascunho, aguardando aprovação

## Intenção e porquê

Aplicação web para selecionar qualquer par negociado na Binance e acompanhar:

1. um gráfico de evolução de preço;
2. um gráfico de candles com tempo configurável (30 s, 1, 2, 3, 5, 10, 15, 30, 45 e 60 min).

O projeto é **estudo** para um sistema futuro que acompanhará ações da Nasdaq, Frankfurt, Londres, Tóquio e Seul. Por isso, o que mais importa aprender aqui é a separação entre "de onde vêm os preços" (provedor de dados) e o resto da aplicação. No sistema de ações, as fontes exigem chave de acesso (que não pode ir para o navegador) e cada bolsa tem fuso, pregão e formato próprios.

## Requisitos definidos pelo usuário

- Selecionar qualquer criptoativo **entre os pares negociados pela Binance**.
- Gráfico de evolução de preços.
- Gráfico de candles com seleção de tempo: 30 s, 1, 2, 3, 5, 10, 15, 30, 45 e 60 min.
- Candles **por enquanto conforme a API da Binance entrega**: apenas os tempos nativos (1, 3, 5, 15, 30 e 60 min) funcionam. 30 s, 2, 10 e 45 min aparecem na tela, mas desativados, para evolução futura.
- Arquitetura: backend .NET + frontend web separado (abordagem A).

## Objetivos

- Funcionar de ponta a ponta com dados reais da Binance (API pública, sem chave).
- Isolar a Binance atrás de uma abstração de provedor, para que um provedor de ações possa ser adicionado depois sem mexer no frontend nem nos endpoints.

## Não-objetivos (agora)

- Montar candles de 30 s, 2, 10 e 45 min a partir de candles menores.
- Login, usuários, favoritos, persistência em banco.
- Indicadores técnicos, desenho no gráfico, ordens de compra/venda.
- Provedores de ações (só a estrutura que os permite).
- Deploy / publicação.

## Anti-objetivos

- Frontend chamando a Binance diretamente: derrubaria o propósito do estudo.
- Código específico da Binance (nomes de intervalo como `"1m"`, formato de array dos klines) vazando para os endpoints ou para o frontend.

## Abordagens consideradas

| Abordagem | Prós | Contras |
|---|---|---|
| **A — Backend .NET 10 + frontend React (escolhida)** | Mesma estrutura que o sistema de ações vai precisar; chave fica no servidor; provedor trocável | Mais partes agora |
| B — Só frontend chamando a Binance | Mais rápido | Não treina chave/provedor; seria refeito |
| C — Blazor | Tudo em C# | Bibliotecas de gráfico são JS; muito interop |

O usuário escolheu **A**.

## Desenho

### Estrutura de pastas *(minha proposta)*

```
cripto/
  src/Cripto.Api/          ASP.NET Core minimal API, .NET 10
  tests/Cripto.Api.Tests/  xUnit
  web/                     React + Vite + TypeScript
  docs/
```

### Backend *(minha proposta)*

**Modelo próprio (independente de provedor):**

- `Instrument` — símbolo (`BTCUSDT`), ativo base (`BTC`), ativo de cotação (`USDT`).
- `CandleInterval` — enum próprio com os 10 tempos pedidos: `S30, M1, M2, M3, M5, M10, M15, M30, M45, H1`.
- `Candle` — tempo de abertura (UTC), abertura, máxima, mínima, fechamento, volume, `IsClosed`.

**Abstração de provedor:**

```csharp
public interface IMarketDataProvider
{
    IReadOnlySet<CandleInterval> SupportedIntervals { get; }
    Task<IReadOnlyList<Instrument>> GetInstrumentsAsync(CancellationToken ct);
    Task<IReadOnlyList<Candle>> GetCandlesAsync(string symbol, CandleInterval interval, int limit, CancellationToken ct);
    IAsyncEnumerable<Candle> StreamCandlesAsync(string symbol, CandleInterval interval, CancellationToken ct);
}
```

**`BinanceMarketDataProvider`:**

- Pares: `GET https://api.binance.com/api/v3/exchangeInfo`, filtrando `status == TRADING`. Lista guardada em memória por 1 hora (é grande e muda pouco).
- Candles: `GET /api/v3/klines?symbol=&interval=&limit=`.
- Tempo real: WebSocket `wss://stream.binance.com:9443/ws/<symbol>@kline_<interval>`.
- Tradução `CandleInterval` → string da Binance fica só aqui. `SupportedIntervals` = M1, M3, M5, M15, M30, H1.

**Endpoints:**

- `GET /api/instruments` — lista de pares.
- `GET /api/intervals` — os 10 tempos, cada um com `supported: true/false` (o frontend desativa os não suportados sem saber nada da Binance).
- `GET /api/candles?symbol=BTCUSDT&interval=M5&limit=500` — histórico. Intervalo não suportado → `400`. Símbolo inexistente → `404`.
- Hub SignalR `/hubs/market` — o cliente chama `Subscribe(symbol, interval)` / `Unsubscribe(...)` e recebe `candle` a cada atualização. O backend abre **uma** conexão com a Binance por combinação símbolo+tempo, compartilhada entre clientes, e a fecha quando o último cliente sai.

### Frontend *(minha proposta)*

- React + Vite + TypeScript; gráficos com **Lightweight Charts** (TradingView, código aberto).
- Layout:

```
┌──────────────────────────────────────────────────────────┐
│ [ Buscar par: BTCUSDT  ▾ ]        Último: 97.412,50 USDT │
├──────────────────────────────────────────────────────────┤
│ Evolução de preço          [1D] [7D] [30D] [1A]          │
│  ~~~~~~~~~~~~~~~~/\~~~~~/\~~~~~~~~~~~ (linha)            │
├──────────────────────────────────────────────────────────┤
│ Candles  [30s] [1m] [2m] [3m] [5m] [10m] [15m] [30m]     │
│          [45m] [1h]     (30s, 2m, 10m, 45m desativados)  │
│  ┃ ┃┃ ┃ ┃┃┃ ┃  (candles + volume)                        │
└──────────────────────────────────────────────────────────┘
```

- **Seleção de par:** campo de busca sobre a lista completa de pares (filtra por símbolo ou ativo base). Padrão: `BTCUSDT`.
- **Evolução de preço:** linha com o preço de fechamento. Períodos e granularidade: 1D → candles de 5 min; 7D → 1 h; 30D → 4 h; 1A → 1 dia. *(Esses intervalos só existem no provedor para este gráfico; ver "Para o construtor".)* Sem atualização ao vivo; recarrega ao trocar par ou período.
- **Candles:** carrega 500 candles do histórico e depois recebe atualizações ao vivo pelo hub. Padrão: 1 min. Botões de tempo não suportados aparecem desativados, com dica "em breve".
- Horários exibidos no fuso do navegador.

### Erros

- Falha da Binance → backend responde `502` com mensagem; frontend mostra aviso no gráfico afetado, sem derrubar a página.
- Queda do WebSocket com a Binance → backend reconecta com espera crescente; SignalR com reconexão automática no cliente.

### Testes *(minha proposta)*

- Unitários: tradução de intervalos e parsing de klines/exchangeInfo da Binance (com JSON de exemplo, sem rede).
- Endpoints: `WebApplicationFactory` com um provedor falso.
- Frontend: sem testes automatizados nesta etapa (é estudo); verificação manual no navegador.

## Para o construtor decidir

- Os intervalos maiores do gráfico de evolução (4 h, 1 dia) não estão no enum `CandleInterval` (que representa os tempos de candles do usuário). Escolha como expô-los: um segundo enum/parâmetro de "período" no provedor, ou um endpoint `/api/history?symbol=&range=1D`. Preferência: endpoint de período, para o frontend não conhecer granularidade.
- Proxy do Vite para o backend em desenvolvimento, portas, CORS.
- Organização interna de pastas do backend.
