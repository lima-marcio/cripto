import type { UTCTimestamp } from 'lightweight-charts'

/**
 * Lightweight Charts renders timestamps as UTC; shifting by the browser offset
 * makes the axis show the user's local time. One offset (the current one) is used
 * for every point: a per-point offset would make times go backwards when daylight
 * saving time ends, which the chart rejects.
 */
export function toChartTime(iso: string): UTCTimestamp {
  const offsetSeconds = new Date().getTimezoneOffset() * 60
  return (Math.floor(Date.parse(iso) / 1000) - offsetSeconds) as UTCTimestamp
}

/** Decimal places that keep cheap assets (e.g. 0.00001234) readable. */
export function decimalsFor(price: number): number {
  if (!Number.isFinite(price) || price <= 0) return 2
  if (price >= 1) return 2
  return Math.min(10, Math.ceil(-Math.log10(price)) + 3)
}

export function priceFormatFor(price: number) {
  const precision = decimalsFor(price)
  return { type: 'price' as const, precision, minMove: 10 ** -precision }
}

export function formatPrice(price: number): string {
  const digits = decimalsFor(price)
  return price.toLocaleString('pt-BR', { minimumFractionDigits: digits, maximumFractionDigits: digits })
}
