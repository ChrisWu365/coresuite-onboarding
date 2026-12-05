import type { EmailOutboxStatus } from './email-outbox-api'

const colours: Record<EmailOutboxStatus, string> = {
  Pending: 'border-amber-200 bg-amber-50 text-amber-700',
  Sent: 'border-emerald-200 bg-emerald-50 text-emerald-700',
  Failed: 'border-rose-200 bg-rose-50 text-rose-700',
  Cancelled: 'border-slate-200 bg-slate-50 text-slate-600',
}

export function EmailOutboxStatusBadge({ status }: Readonly<{ status: EmailOutboxStatus }>) {
  return <span className={`rounded-full border px-2.5 py-0.5 text-xs font-medium ${colours[status]}`}>{status}</span>
}
