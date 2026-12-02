import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import type { CandleUpdate } from './types'

export type HubStatus = 'reconnecting' | 'reconnected'

export interface MarketHub {
  start(): Promise<void>
  subscribe(symbol: string, interval: string): Promise<void>
  unsubscribe(symbol: string, interval: string): Promise<void>
  /** Notifies connection drops and recoveries; returns a function that removes the listener. */
  onStatus(listener: (status: HubStatus) => void): () => void
}

export function createMarketHub(onCandle: (update: CandleUpdate) => void): MarketHub {
  const connection = new HubConnectionBuilder()
    .withUrl('/hubs/market')
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build()

  connection.on('candle', onCandle)

  const listeners = new Set<(status: HubStatus) => void>()
  // The server forgets the subscriptions of a dropped connection; listeners reload and resubscribe.
  connection.onreconnecting(() => listeners.forEach((l) => l('reconnecting')))
  connection.onreconnected(() => listeners.forEach((l) => l('reconnected')))

  let started: Promise<void> | null = null
  // A failed first start is not retried by withAutomaticReconnect, so allow the next call to try again.
  const start = () =>
    (started ??= connection.start().catch((error: unknown) => {
      started = null
      throw error
    }))

  return {
    start,
    async subscribe(symbol, interval) {
      await start()
      await connection.invoke('Subscribe', symbol, interval)
    },
    async unsubscribe(symbol, interval) {
      await start()
      await connection.invoke('Unsubscribe', symbol, interval)
    },
    onStatus(listener) {
      listeners.add(listener)
      return () => listeners.delete(listener)
    },
  }
}
