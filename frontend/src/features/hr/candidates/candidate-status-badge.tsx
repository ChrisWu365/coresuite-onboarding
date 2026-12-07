import type { CandidateStatus } from './candidates-api'

const badgeBase = 'inline-flex rounded-full border px-2.5 py-0.5 text-xs font-medium'

const amber = 'border-amber-200 bg-amber-50 text-amber-700'
const emerald = 'border-emerald-200 bg-emerald-50 text-emerald-700'
const styles: Record<CandidateStatus, { label: string; className: string }> = {
  Draft: { label: 'Draft', className: 'border-slate-200 bg-slate-100 text-slate-600' },
  Invited: { label: 'Invited', className: amber },
  DetailsSubmitted: { label: 'Details submitted', className: amber },
  PendingReview: { label: 'Pending review', className: amber },
  ContractReady: { label: 'Contract ready', className: amber },
  ContractSigned: { label: 'Contract signed', className: emerald },
  ReadyForActivation: { label: 'Ready for activation', className: emerald },
  Active: { label: 'Active', className: emerald },
  Rejected: { label: 'Rejected', className: 'border-rose-200 bg-rose-50 text-rose-700' },
}

export function statusLabel(status: CandidateStatus): string {
  return styles[status].label
}

export function CandidateStatusBadge({ status }: Readonly<{ status: CandidateStatus }>) {
  const { label, className } = styles[status]
  return <span className={`${badgeBase} ${className}`}>{label}</span>
}
