import { useState } from 'react'
import { errorMessage } from '@/api/api-field-error'
import { Button } from '@/components/ui/button'
import { PortalCard } from '@/features/hr/shared/portal-states'
import { StatusBadge } from '@/features/hr/shared/status-badge'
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
    <li>
      <PortalCard title={`${item.title} v${item.version}`} level={2} meta={<StatusBadge kind="hsAcknowledgement" status={item.status} />}>
        {item.description && <p className="text-sm text-body">{item.description}</p>}
        <p className="text-[13px] text-muted-foreground">
          Assigned {formatDateTime(item.assignedAt)}
          {item.acknowledgedAt && ` · Acknowledged ${formatDateTime(item.acknowledgedAt)}`}
        </p>
        {error && (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        )}
        <div className="flex flex-col gap-2.5">
          <Button type="button" size="lg" variant="secondary" className="w-full" disabled={busy} onClick={() => void download()}>
            Download PDF
          </Button>
          {pending && (
            <Button type="button" size="lg" className="w-full" disabled={busy} onClick={() => void acknowledge()}>
              I have read and acknowledge
            </Button>
          )}
        </div>
      </PortalCard>
    </li>
  )
}
