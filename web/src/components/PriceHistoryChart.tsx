import { useEffect, useRef, useState } from 'react'
import { LineSeries, createChart, type IChartApi, type ISeriesApi } from 'lightweight-charts'
import { getHistory } from '../api/client'
import type { HistoryRange } from '../api/types'
import { baseChartOptions, colors } from '../lib/chartTheme'
import { priceFormatFor, toChartTime } from '../lib/format'
import { Panel, Segmented } from './Panel'

const ranges: { id: HistoryRange; label: string }[] = [
  { id: 'Day1', label: '1D' },
  { id: 'Week1', label: '7D' },
  { id: 'Month1', label: '30D' },
  { id: 'Year1', label: '1A' },
]

export function PriceHistoryChart({ symbol }: { symbol: string }) {
  const [range, setRange] = useState<HistoryRange>('Day1')
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const containerRef = useRef<HTMLDivElement>(null)
  const chartRef = useRef<IChartApi | null>(null)
  const seriesRef = useRef<ISeriesApi<'Line'> | null>(null)

  useEffect(() => {
    const chart = createChart(containerRef.current!, baseChartOptions)
    chart.applyOptions({ timeScale: { fixLeftEdge: true, fixRightEdge: true } })
    seriesRef.current = chart.addSeries(LineSeries, { color: colors.line, lineWidth: 2, priceLineVisible: false })
    chartRef.current = chart
    return () => chart.remove()
  }, [])

  useEffect(() => {
    const abort = new AbortController()
    setError(null)
    setLoading(true)
    getHistory(symbol, range, abort.signal)
      .then((candles) => {
        const series = seriesRef.current!
        const last = candles.at(-1)?.close ?? 0
        series.applyOptions({ priceFormat: priceFormatFor(last) })
        series.setData(candles.map((c) => ({ time: toChartTime(c.openTime), value: c.close })))
        chartRef.current!.applyOptions({ timeScale: { timeVisible: range !== 'Year1' } })
        // autoSize applies the container size asynchronously; fit after layout.
        requestAnimationFrame(() => chartRef.current?.timeScale().fitContent())
      })
      .catch((e: Error) => { if (!abort.signal.aborted) setError(e.message) })
      .finally(() => { if (!abort.signal.aborted) setLoading(false) })
    return () => abort.abort()
  }, [symbol, range])

  return (
    <Panel
      kicker="Fechamento"
      title="Evolução de preço"
      error={error}
      loading={loading}
      actions={<Segmented options={ranges} value={range} onChange={setRange} />}
    >
      <div ref={containerRef} className="h-56 w-full" />
    </Panel>
  )
}
