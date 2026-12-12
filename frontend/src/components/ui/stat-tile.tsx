import { cn } from 'cn'

type Props = Readonly<{
  label: string
  value: string | number
  /** "warning" colours the value: work that waits for the admin. */
  tone?: 'warning'
}>

/** One headline figure in its own bordered tile: the label above a large value. */
export function StatTile({ label, value, tone }: Props) {
  return (
    <div data-slot="stat-tile" className="rounded-card border border-border bg-surface px-4 py-3.5">
      <div className="text-[13px] font-medium text-body">{label}</div>
      <div className={cn('text-2xl leading-[30px] font-semibold tabular-nums', tone === 'warning' ? 'text-warning' : 'text-foreground')}>{value}</div>
    </div>
  )
}
