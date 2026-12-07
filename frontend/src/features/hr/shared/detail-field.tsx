import type { ReactNode } from 'react'

/** A label and its value; an empty value reads "Not provided". */
export function DetailField({ label, children }: Readonly<{ label: string; children: ReactNode }>) {
  return (
    <div className="flex flex-col gap-0.5">
      <dt className="text-xs font-medium text-slate-500">{label}</dt>
      <dd className="text-sm break-words">{children ?? <span className="text-slate-400">Not provided</span>}</dd>
    </div>
  )
}
