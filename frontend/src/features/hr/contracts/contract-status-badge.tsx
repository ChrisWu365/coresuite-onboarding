import type { ContractStatus } from './contracts-api'

const badge = 'rounded-full border px-2.5 py-0.5 text-xs font-medium'
const green = 'border-emerald-200 bg-emerald-50 text-emerald-700'
const amber = 'border-amber-200 bg-amber-50 text-amber-700'
const red = 'border-rose-200 bg-rose-50 text-rose-700'
const grey = 'border-slate-200 bg-slate-100 text-slate-600'

const styles: Record<ContractStatus, { label: string; classes: string }> = {
  Draft: { label: 'Draft', classes: grey },
  ReadyToSend: { label: 'Ready to send', classes: grey },
  Sent: { label: 'Sent', classes: amber },
  Signed: { label: 'Signed', classes: green },
  Cancelled: { label: 'Cancelled', classes: grey },
  Expired: { label: 'Expired', classes: red },
}

export function ContractStatusBadge({ status }: Readonly<{ status: ContractStatus }>) {
  const { label, classes } = styles[status]
  return <span className={`${badge} ${classes}`}>{label}</span>
}
