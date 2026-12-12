import type { ReactNode } from 'react'
import { cn } from 'cn'

type Props = Readonly<{
  label: string
  /** "stacked": label above the value (summary grids). "inline": label beside the value (side panels). */
  layout?: 'stacked' | 'inline'
  children?: ReactNode
}>

/** A label and its value (a `dt` / `dd` pair for a `dl`); an empty value reads "Not provided". */
export function Field({ label, layout = 'stacked', children }: Props) {
  const inline = layout === 'inline'
  return (
    <div className={cn(inline ? 'flex gap-3 border-t border-divider py-2' : 'flex min-w-0 flex-col gap-0.5')}>
      <dt className={cn('text-muted-foreground', inline ? 'w-28 flex-none text-[13px] leading-5' : 'text-xs leading-4')}>{label}</dt>
      <dd className={cn('min-w-0 text-sm leading-5 font-medium break-words text-foreground', inline && 'flex-1')}>
        {children ?? <span className="font-normal text-muted-foreground">Not provided</span>}
      </dd>
    </div>
  )
}
