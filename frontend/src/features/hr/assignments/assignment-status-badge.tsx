const badge = 'rounded-full border px-2.5 py-0.5 text-xs font-medium'
const active = 'border-emerald-200 bg-emerald-50 text-emerald-700'
const ended = 'border-slate-200 bg-slate-100 text-slate-600'

export function AssignmentStatusBadge({ isActive }: Readonly<{ isActive: boolean }>) {
  return <span className={`${badge} ${isActive ? active : ended}`}>{isActive ? 'Active' : 'Ended'}</span>
}
