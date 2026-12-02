import type { Candle, HistoryRange, Instrument, IntervalInfo } from './types'

async function getJson<T>(url: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(url, { signal })
  if (!response.ok) {
    let message = `Erro ${response.status}`
    try {
      const problem = await response.json()
      message = problem.detail ?? problem.title ?? message
    } catch {
      // body was not ProblemDetails
    }
    throw new Error(message)
  }
  return response.json() as Promise<T>
}

const q = encodeURIComponent

export const getInstruments = (signal?: AbortSignal) => getJson<Instrument[]>('/api/instruments', signal)

export const getIntervals = (signal?: AbortSignal) => getJson<IntervalInfo[]>('/api/intervals', signal)

export const getCandles = (symbol: string, interval: string, limit = 500, signal?: AbortSignal) =>
  getJson<Candle[]>(`/api/candles?symbol=${q(symbol)}&interval=${q(interval)}&limit=${limit}`, signal)

export const getHistory = (symbol: string, range: HistoryRange, signal?: AbortSignal) =>
  getJson<Candle[]>(`/api/history?symbol=${q(symbol)}&range=${q(range)}`, signal)
