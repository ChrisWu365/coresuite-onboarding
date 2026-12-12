import { useState } from 'react'
import { errorMessage } from '@/api/api-field-error'
import { Button } from '@/components/ui/button'
import { formatDateTime } from '@/features/hr/shared/format-date-time'
import { saveBlob } from '@/features/hr/shared/save-blob'
import { acknowledgeHsPortalItem, downloadHsPortalItem, HsPortalApiError, type HsPortalBlock, type HsPortalItem } from './hs-portal-api'

type Props = Readonly<{
  token: string
  item: HsPortalItem
  onAcknowledged: (item: HsPortalItem) => void
  onSuperseded: () => void
  onBlocked: (block: HsPortalBlock) => void
}>

/** One document version: download its PDF and, while pending, acknowledge it (one click, no prior download needed). */
export function HsPortalItemCard({ token, item, onAcknowledged, onSuperseded, onBlocked }: Props) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string>()

  // A 404 on the PDF means this item is no longer visible (superseded), not that the whole link is invalid.
  async function run(action: () => Promise<void>, gone404 = false) {
    setBusy(true)
    setError(undefined)
    try {
      await action()
    } catch (failure) {
      if (gone404 && failure instanceof HsPortalApiError && failure.status === 404) onSuperseded()
      else if (failure instanceof HsPortalApiError && failure.block) onBlocked(failure.block)
      else if (failure instanceof HsPortalApiError && failure.status === 409) onSuperseded()
      else setError(failure instanceof HsPortalApiError && failure.status === 429 ? errorMessage(failure) : 'Something went wrong. Please try again.')
    } finally {
      setBusy(false)
    }
  }

  const download = () => run(async () => saveBlob(await downloadHsPortalItem(token, item.id), `${item.title} v${item.version}.pdf`), true)
  const acknowledge = () => run(async () => onAcknowledged(await acknowledgeHsPortalItem(token, item.id)))
  const pending = item.status === 'Pending'

  return (
    <li className="flex flex-col gap-3 rounded-lg border border-slate-200/80 bg-white p-6 shadow-xs">
      <div className="flex items-start justify-between gap-3">
        <h2 className="text-base font-semibold">
          {item.title} <span className="font-normal text-slate-500">v{item.version}</span>
        </h2>
        <span
          className={`rounded-full border px-2.5 py-0.5 text-xs font-medium ${pending ? 'border-amber-200 bg-amber-50 text-amber-700' : 'border-emerald-200 bg-emerald-50 text-emerald-700'}`}
        >
          {item.status}
        </span>
      </div>
      {item.description && <p className="text-sm text-slate-600">{item.description}</p>}
      <p className="text-xs text-slate-500">
        Assigned {formatDateTime(item.assignedAt)}
        {item.acknowledgedAt && ` · Acknowledged ${formatDateTime(item.acknowledgedAt)}`}
      </p>
      {error && (
        <p role="alert" className="text-sm text-rose-700">
          {error}
        </p>
      )}
      <div className="flex gap-2">
        <Button type="button" variant="secondary" disabled={busy} onClick={() => void download()}>
          Download PDF
        </Button>
        {pending && (
          <Button type="button" disabled={busy} onClick={() => void acknowledge()}>
            I have read and acknowledge
          </Button>
        )}
      </div>
    </li>
  )
}
