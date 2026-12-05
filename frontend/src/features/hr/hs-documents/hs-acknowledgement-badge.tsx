import type { EmployeeHsAcknowledgement } from './hs-documents-api'

const badge = 'rounded-full border px-2.5 py-0.5 text-xs font-medium'

/** Pending / Acknowledged; a pending row of an older version reads "Superseded" (a newer version was published). */
export function HsAcknowledgementBadge({ row }: Readonly<{ row: EmployeeHsAcknowledgement }>) {
  if (row.isSuperseded) return <span className={`${badge} border-slate-200 bg-slate-100 text-slate-600`}>Superseded</span>
  const colour = row.status === 'Acknowledged' ? 'border-emerald-200 bg-emerald-50 text-emerald-700' : 'border-amber-200 bg-amber-50 text-amber-700'
  return <span className={`${badge} ${colour}`}>{row.status}</span>
}
