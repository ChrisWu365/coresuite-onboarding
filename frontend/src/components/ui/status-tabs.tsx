import { cn } from 'cn'

export type StatusTab = Readonly<{
  key: string
  label: string
  /** Shown beside the label when present. */
  count?: number
  /** "warning" colours a count above zero: work that waits for the admin. */
  tone?: 'warning'
}>

type Props = Readonly<{
  tabs: readonly StatusTab[]
  value: string
  onChange: (key: string) => void
  /** The nav's accessible name. */
  label?: string
}>

/** Text tabs with an accent underline on the selected one: a `nav` of `aria-pressed` buttons. */
export function StatusTabs({ tabs, value, onChange, label = 'Status filter' }: Props) {
  return (
    <nav aria-label={label} className="flex flex-wrap gap-0.5">
      {tabs.map((tab) => {
        const selected = tab.key === value
        return (
          <button
            key={tab.key}
            type="button"
            aria-pressed={selected}
            onClick={() => onChange(tab.key)}
            className={cn(
              '-mb-px flex h-12 items-center gap-1.5 border-b-2 px-2.5 text-sm',
              selected ? 'border-accent font-semibold text-foreground' : 'border-transparent font-medium text-body hover:text-foreground',
            )}
          >
            {tab.label}
            {tab.count !== undefined && ' '}
            {tab.count !== undefined && (
              <span className={cn('text-xs font-medium tabular-nums', tab.tone === 'warning' && tab.count > 0 ? 'text-warning' : 'text-muted-foreground')}>
                {tab.count}
              </span>
            )}
          </button>
        )
      })}
    </nav>
  )
}
