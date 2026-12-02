export interface Instrument {
  symbol: string
  baseAsset: string
  quoteAsset: string
}

export interface IntervalInfo {
  id: string
  label: string
  supported: boolean
}

export interface Candle {
  openTime: string
  open: number
  high: number
  low: number
  close: number
  volume: number
  isClosed: boolean
}

export interface CandleUpdate {
  symbol: string
  interval: string
  candle: Candle
}

export type HistoryRange = 'Day1' | 'Week1' | 'Month1' | 'Year1'
