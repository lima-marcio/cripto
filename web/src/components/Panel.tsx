import type { ReactNode } from 'react'

interface PanelProps {
  title: string
  kicker: string
  actions?: ReactNode
  error?: string | null
  loading?: boolean
  children: ReactNode
}

export function Panel({ title, kicker, actions, error, loading, children }: PanelProps) {
  return (
    <section className="relative flex flex-col border border-line bg-panel">
      <header className="flex flex-wrap items-end justify-between gap-3 border-b border-line px-5 pt-4 pb-3">
        <div>
          <p className="font-mono text-[10px] tracking-[0.25em] text-muted uppercase">{kicker}</p>
          <h2 className="font-display text-lg font-medium text-ink">{title}</h2>
        </div>
        {actions}
      </header>
      <div className="relative flex-1">
        {children}
        {loading && !error && (
          <div className="pointer-events-none absolute top-3 left-5 font-mono text-[11px] text-muted animate-pulse">
            carregando…
          </div>
        )}
        {error && (
          <div className="absolute inset-0 flex items-center justify-center bg-panel/85 px-6 text-center">
            <p className="max-w-sm border-l-2 border-down pl-3 text-left font-mono text-xs text-down">{error}</p>
          </div>
        )}
      </div>
    </section>
  )
}

interface SegmentedProps<T extends string> {
  options: { id: T; label: string; disabled?: boolean; hint?: string }[]
  value: T
  onChange: (value: T) => void
}

export function Segmented<T extends string>({ options, value, onChange }: SegmentedProps<T>) {
  return (
    <div className="flex flex-wrap gap-px bg-line p-px" role="group">
      {options.map((o) => (
        <button
          key={o.id}
          type="button"
          disabled={o.disabled}
          title={o.hint}
          aria-pressed={o.id === value}
          onClick={() => onChange(o.id)}
          className={[
            'px-2.5 py-1 font-mono text-[11px] transition-colors duration-150',
            o.id === value ? 'bg-accent text-bg' : 'bg-panel text-ink/80 hover:bg-raise hover:text-ink',
            'disabled:cursor-not-allowed disabled:bg-panel disabled:text-muted/40 disabled:line-through',
          ].join(' ')}
        >
          {o.label}
        </button>
      ))}
    </div>
  )
}
