import type { CandidateStatus } from './candidates-api'

const badgeBase = 'inline-flex rounded-full border px-2.5 py-0.5 text-xs font-medium'

const amber = 'border-amber-200 bg-amber-50 text-amber-700'
const styles: Record<CandidateStatus, { label: string; className: string }> = {
  Draft: { label: 'Draft', className: 'border-slate-200 bg-slate-100 text-slate-600' },
  Submitted: { label: 'Submitted', className: amber },
  PendingReview: { label: 'Pending review', className: amber },
  ChangesRequested: { label: 'Changes requested', className: amber },
  Approved: { label: 'Approved', className: 'border-emerald-200 bg-emerald-50 text-emerald-700' },
  Rejected: { label: 'Rejected', className: 'border-rose-200 bg-rose-50 text-rose-700' },
}

export function statusLabel(status: CandidateStatus): string {
  return styles[status].label
}

export function CandidateStatusBadge({ status }: Readonly<{ status: CandidateStatus }>) {
  const { label, className } = styles[status]
  return <span className={`${badgeBase} ${className}`}>{label}</span>
}
