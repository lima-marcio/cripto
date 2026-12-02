import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { getInstruments, getIntervals } from './api/client'
import { createMarketHub } from './api/hub'
import type { CandleUpdate, Instrument, IntervalInfo } from './api/types'
import { CandleChart } from './components/CandleChart'
import { PriceHistoryChart } from './components/PriceHistoryChart'
import { SymbolPicker } from './components/SymbolPicker'
import { formatPrice } from './lib/format'

const DefaultSymbol = 'BTCUSDT'

export default function App() {
  const [instruments, setInstruments] = useState<Instrument[]>([])
  const [intervals, setIntervals] = useState<IntervalInfo[]>([])
  const [symbol, setSymbol] = useState(DefaultSymbol)
  const [lastPrice, setLastPrice] = useState<number | null>(null)
  const [bootError, setBootError] = useState<string | null>(null)

  const candleHandler = useRef<(u: CandleUpdate) => void>(() => {})
  const hub = useMemo(() => createMarketHub((u) => candleHandler.current(u)), [])
  const setCandleHandler = useCallback((h: (u: CandleUpdate) => void) => { candleHandler.current = h }, [])

  useEffect(() => {
    hub.start().catch(() => setBootError('Sem conexão ao vivo com o servidor.'))
    Promise.all([getInstruments(), getIntervals()])
      .then(([i, iv]) => { setInstruments(i); setIntervals(iv) })
      .catch((e: Error) => setBootError(e.message))
  }, [hub])

  const changeSymbol = (s: string) => {
    setLastPrice(null)
    setSymbol(s)
  }

  const instrument = instruments.find((i) => i.symbol === symbol)

  return (
    <div className="min-h-screen bg-bg text-ink">
      <div className="mx-auto max-w-7xl px-5 py-8 md:px-10">
        <header className="mb-8 grid gap-6 md:grid-cols-12 md:items-end">
          <div className="md:col-span-7">
            <p className="font-mono text-[10px] tracking-[0.3em] text-muted uppercase">Cripto · gráficos · Binance spot</p>
            <h1 className="mt-2 font-display text-5xl leading-none font-semibold tracking-tight md:text-7xl">
              {instrument?.baseAsset ?? symbol}
              <span className="text-muted">/{instrument?.quoteAsset ?? ''}</span>
            </h1>
            <p className="mt-3 font-mono text-2xl text-accent tabular-nums md:text-3xl" aria-live="polite">
              {lastPrice === null ? '—' : formatPrice(lastPrice)}
              <span className="ml-2 text-sm text-muted">{instrument?.quoteAsset}</span>
            </p>
          </div>
          <div className="md:col-span-5 md:justify-self-end">
            <SymbolPicker instruments={instruments} value={symbol} onChange={changeSymbol} />
          </div>
        </header>

        {bootError && (
          <p className="mb-4 border-l-2 border-down pl-3 font-mono text-xs text-down">{bootError}</p>
        )}

        <main className="grid gap-5">
          <PriceHistoryChart symbol={symbol} />
          {intervals.length > 0 && (
            <CandleChart
              symbol={symbol}
              intervals={intervals}
              hub={hub}
              setCandleHandler={setCandleHandler}
              onLastPrice={setLastPrice}
            />
          )}
        </main>

        <footer className="mt-8 font-mono text-[10px] text-muted">
          Horários no fuso do navegador · dados públicos da Binance · projeto de estudo
        </footer>
      </div>
    </div>
  )
}
