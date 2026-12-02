import { useMemo, useRef, useState } from 'react'
import type { Instrument } from '../api/types'

const MaxResults = 50

interface SymbolPickerProps {
  instruments: Instrument[]
  value: string
  onChange: (symbol: string) => void
}

export function SymbolPicker({ instruments, value, onChange }: SymbolPickerProps) {
  const [query, setQuery] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)
  const inputRef = useRef<HTMLInputElement>(null)

  const results = useMemo(() => {
    const term = query.trim().toUpperCase()
    const matches = term
      ? instruments.filter((i) => i.symbol.includes(term) || i.baseAsset.includes(term))
      : instruments
    // Exact base-asset matches first: "ETH" should surface ETHUSDT before LDOETH.
    return [...matches]
      .sort((a, b) => Number(b.baseAsset === term) - Number(a.baseAsset === term))
      .slice(0, MaxResults)
  }, [instruments, query])

  const choose = (symbol: string) => {
    onChange(symbol)
    setQuery('')
    setOpen(false)
    inputRef.current?.blur()
  }

  return (
    <div className="relative w-full max-w-xs">
      <label className="mb-1 block font-mono text-[10px] tracking-[0.25em] text-muted uppercase" htmlFor="symbol">
        Par · {instruments.length.toLocaleString('pt-BR')} na Binance
      </label>
      <input
        id="symbol"
        ref={inputRef}
        value={open ? query : value}
        placeholder="Buscar: btc, eth, sol…"
        autoComplete="off"
        spellCheck={false}
        onFocus={() => { setOpen(true); setActive(0) }}
        onBlur={() => setTimeout(() => setOpen(false), 120)}
        onChange={(e) => { setQuery(e.target.value); setActive(0) }}
        onKeyDown={(e) => {
          if (e.key === 'ArrowDown') { e.preventDefault(); setActive((a) => Math.min(a + 1, results.length - 1)) }
          if (e.key === 'ArrowUp') { e.preventDefault(); setActive((a) => Math.max(a - 1, 0)) }
          if (e.key === 'Enter' && results[active]) choose(results[active].symbol)
          if (e.key === 'Escape') { setOpen(false); inputRef.current?.blur() }
        }}
        className="w-full border border-line bg-panel px-3 py-2 font-mono text-sm text-ink uppercase outline-none transition-colors placeholder:text-muted/60 placeholder:normal-case focus:border-accent"
      />
      {open && (
        <ul className="absolute z-20 mt-1 max-h-80 w-full overflow-auto border border-line bg-raise shadow-2xl shadow-black/60">
          {results.length === 0 && <li className="px-3 py-2 font-mono text-xs text-muted">Nenhum par encontrado</li>}
          {results.map((i, index) => (
            <li key={i.symbol}>
              <button
                type="button"
                onMouseDown={(e) => e.preventDefault()}
                onClick={() => choose(i.symbol)}
                onMouseEnter={() => setActive(index)}
                className={`flex w-full items-baseline justify-between px-3 py-1.5 text-left font-mono text-xs ${
                  index === active ? 'bg-accent/15 text-ink' : 'text-ink/80'
                }`}
              >
                <span>{i.baseAsset}<span className="text-muted">/{i.quoteAsset}</span></span>
                <span className="text-[10px] text-muted">{i.symbol}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
