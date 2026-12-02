import { ColorType, type DeepPartial, type ChartOptions } from 'lightweight-charts'

export const colors = {
  up: '#3ddc97',
  down: '#ff6b57',
  line: '#e8c547',
  text: '#8a918c',
  grid: '#1b1f1d',
  border: '#262b28',
}

export const baseChartOptions: DeepPartial<ChartOptions> = {
  autoSize: true,
  layout: {
    background: { type: ColorType.Solid, color: 'transparent' },
    textColor: colors.text,
    fontFamily: "'JetBrains Mono', monospace",
    fontSize: 11,
    attributionLogo: true,
  },
  grid: {
    vertLines: { color: colors.grid },
    horzLines: { color: colors.grid },
  },
  rightPriceScale: { borderColor: colors.border },
  timeScale: { borderColor: colors.border, timeVisible: true, secondsVisible: false },
  crosshair: { mode: 0 },
}
