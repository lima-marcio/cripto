import { useEffect, useRef, useState } from 'react'
import {
  CandlestickSeries,
  HistogramSeries,
  createChart,
  type ISeriesApi,
  type IChartApi,
} from 'lightweight-charts'
import { getCandles } from '../api/client'
import type { MarketHub } from '../api/hub'
import type { Candle, CandleUpdate, IntervalInfo } from '../api/types'
import { baseChartOptions, colors } from '../lib/chartTheme'
import { priceFormatFor, toChartTime } from '../lib/format'
import { Panel, Segmented } from './Panel'

const DefaultInterval = 'M1'

interface CandleChartProps {
  symbol: string
  intervals: IntervalInfo[]
  hub: MarketHub
  /** Registers the handler that receives live updates from the hub. */
  setCandleHandler: (handler: (update: CandleUpdate) => void) => void
  onLastPrice: (price: number) => void
}

const toBar = (c: Candle) => ({ time: toChartTime(c.openTime), open: c.open, high: c.high, low: c.low, close: c.close })
const toVolume = (c: Candle) => ({
  time: toChartTime(c.openTime),
  value: c.volume,
  color: c.close >= c.open ? `${colors.up}55` : `${colors.down}55`,
})

export function CandleChart({ symbol, intervals, hub, setCandleHandler, onLastPrice }: CandleChartProps) {
  const [interval, setCandleInterval] = useState(DefaultInterval)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const [live, setLive] = useState(false)
  const [reloadKey, setReloadKey] = useState(0)
  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const candlesRef = useRef<ISeriesApi<'Candlestick'> | null>(null)
  const volumeRef = useRef<ISeriesApi<'Histogram'> | null>(null)
  const currentRef = useRef({ symbol, interval })
  const onLastPriceRef = useRef(onLastPrice)
  onLastPriceRef.current = onLastPrice

  useEffect(() => {
    const chart = createChart(containerRef.current!, baseChartOptions)
    candlesRef.current = chart.addSeries(CandlestickSeries, {
      upColor: colors.up,
      downColor: colors.down,
      borderVisible: false,
      wickUpColor: colors.up,
      wickDownColor: colors.down,
    })
    volumeRef.current = chart.addSeries(HistogramSeries, { priceScaleId: '', priceFormat: { type: 'volume' }, lastValueVisible: false, priceLineVisible: false })
    volumeRef.current.priceScale().applyOptions({ scaleMargins: { top: 0.82, bottom: 0 } })
    candlesRef.current.priceScale().applyOptions({ scaleMargins: { top: 0.08, bottom: 0.22 } })
    chartRef.current = chart
    return () => chart.remove()
  }, [])

  useEffect(() => {
    setCandleHandler((update) => {
      const current = currentRef.current
      // Late messages from the previous pair/interval must never reach the chart.
      if (update.symbol !== current.symbol || update.interval !== current.interval) return
      try {
        candlesRef.current?.update(toBar(update.candle))
        volumeRef.current?.update(toVolume(update.candle))
        onLastPriceRef.current(update.candle.close)
        setLive(true)
      } catch {
        // Older than the last bar (e.g. a duplicate after reconnect): ignore.
      }
    })
  }, [setCandleHandler])

  // After a dropped connection: candles were missed and the subscription is gone, so reload both.
  useEffect(
    () =>
      hub.onStatus((status) => {
        setLive(false)
        if (status === 'reconnected') setReloadKey((k) => k + 1)
      }),
    [hub],
  )

  useEffect(() => {
    const abort = new AbortController()
    currentRef.current = { symbol, interval }
    setError(null)
    setLoading(true)
    setLive(false)

    getCandles(symbol, interval, 500, abort.signal)
      .then(async (candles) => {
        if (abort.signal.aborted) return
        const last = candles.at(-1)
        candlesRef.current!.applyOptions({ priceFormat: priceFormatFor(last?.close ?? 0) })
        candlesRef.current!.setData(candles.map(toBar))
        volumeRef.current!.setData(candles.map(toVolume))
        chartRef.current!.timeScale().applyOptions({ secondsVisible: false })
        chartRef.current!.timeScale().scrollToRealTime()
        if (last) onLastPriceRef.current(last.close)
        setLoading(false)
        await hub.subscribe(symbol, interval)
      })
      .catch((e: Error) => {
        if (abort.signal.aborted) return
        setLoading(false)
        setError(e.message || 'Falha ao carregar candles.')
      })

    return () => {
      abort.abort()
      hub.unsubscribe(symbol, interval).catch(() => {})
    }
  }, [symbol, interval, hub, reloadKey])

  const options = intervals.map((i) => ({
    id: i.id,
    label: i.label,
    disabled: !i.supported,
    hint: i.supported ? undefined : 'em breve',
  }))

  return (
    <Panel
      kicker={live ? '● ao vivo' : 'candles'}
      title={`Candles · ${intervals.find((i) => i.id === interval)?.label ?? ''}`}
      error={error}
      loading={loading}
      actions={<Segmented options={options} value={interval} onChange={setCandleInterval} />}
    >
      <div ref={containerRef} className="h-[26rem] w-full" />
    </Panel>
  )
}
