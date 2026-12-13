import type { ReactNode } from 'react'

export type SummaryRow = Readonly<{ label: string; value?: ReactNode }>

/** Label / value rows, the value on the right and heavier than its label; an empty value reads "Not provided". */
export function SummaryRows({ rows }: Readonly<{ rows: readonly SummaryRow[] }>) {
  return (
    <dl className="flex flex-col">
      {rows.map(({ label, value }) => (
        <div key={label} className="flex justify-between gap-3 border-t border-divider py-2 first:border-t-0 first:pt-0">
          <dt className="text-muted-foreground">{label}</dt>
          <dd className="min-w-0 text-right font-medium break-words text-foreground">
            {value ?? <span className="font-normal text-muted-foreground">Not provided</span>}
          </dd>
        </div>
      ))}
    </dl>
  )
}
