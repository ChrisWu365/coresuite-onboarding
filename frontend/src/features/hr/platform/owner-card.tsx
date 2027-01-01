import { useRef, useState } from 'react'
import { errorMessage } from '@/api/api-field-error'
import { PlatformApiError } from '@/api/platform-api-error'
import { Alert } from '@/components/ui/alert'
import { ActionDialog } from '@/components/ui/action-dialog'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { MailFailedAlert, OwnerInviteForm } from './owner-invite-form'
import { ReplacementDialog } from './replacement-dialog'
import { resendOwnerInvitation, revokeOwnerInvitation, type TenantDetail } from './platform-api'

type Props = Readonly<{
  company: TenantDetail
  /** The request worked: the company as the server now has it, and what to tell the administrator. */
  onDone: (company: TenantDetail, title: string, text: string) => void
  /** A 409: the company is not what the page showed, so it is read again. */
  onConflict: () => void
  /** A 409 `tenant_stale` from the replacement dialog: the page offers Reload. */
  onStale: () => void
}>

const replaced = { title: 'Replacement invitation sent', text: 'Its owners were told by email.' }
const sent = { title: 'Invitation sent', text: 'The email with the link went to the owner. It works for 7 days.' }

/**
 * AC-34.8, AC-34.26: no owner yet (invite one), an open invitation (resend or revoke; also while owners exist, AC-34.18), or owners (invite a replacement, AC-34.17).
 * A suspended or expired company takes no invitation: the server answers 409, and the card says what to change first.
 */
export function OwnerCard({ company, onDone, onConflict, onStale }: Props) {
  const { owner } = company
  const blocked = !company.hasAccess
  const [failure, setFailure] = useState<unknown>()
  const [busy, setBusy] = useState(false)
  const [revoking, setRevoking] = useState(false)
  const [replacing, setReplacing] = useState(false)
  const revoked = useRef<TenantDetail>(undefined)

  async function resend() {
    setBusy(true)
    setFailure(undefined)
    try {
      onDone(await resendOwnerInvitation(company.id), 'Invitation resent', 'The earlier link stops working. The new one lasts 7 days.')
    } catch (error) {
      setFailure(error)
      if (error instanceof PlatformApiError && error.status === 409) onConflict()
    } finally {
      setBusy(false)
    }
  }

  const mailFailure = failure instanceof PlatformApiError && failure.status === 502 ? failure : undefined
  return (
    <Card>
      <CardHeader title="Owner" />
      <CardContent className="flex flex-col items-start gap-3">
        {mailFailure && <MailFailedAlert error={mailFailure} />}
        {failure !== undefined && !mailFailure && <Alert tone="danger" title={errorMessage(failure)} className="w-full" />}
        {owner.email && (
          <div className="flex w-full flex-wrap items-center gap-x-3 gap-y-2 rounded-control border border-border px-3 py-2.5">
            <div className="min-w-55 flex-1">
              <div className="font-medium text-foreground [overflow-wrap:anywhere]">{owner.email}</div>
              <div className="flex items-center gap-2 text-[13px] text-muted-foreground">
                {owner.kind === 'HasOwner' && 'Replacement owner · '}
                {owner.expired ? <StatusBadge kind="invitation" status="Expired" /> : owner.expiresAt && `Invitation expires ${formatNzDate(owner.expiresAt)}`}
              </div>
            </div>
            {!blocked && (
              <>
                <Button variant="ghost" size="sm" disabled={busy} onClick={() => void resend()}>
                  Resend
                </Button>
                <Button variant="ghost" size="sm" disabled={busy} onClick={() => setRevoking(true)}>
                  Revoke
                </Button>
              </>
            )}
          </div>
        )}
        {owner.kind === 'HasOwner' && <p>This company has an owner. Its owners invite and manage members.</p>}
        {owner.kind === 'HasOwner' && !blocked && (
          <Button variant="secondary" onClick={() => setReplacing(true)}>
            Invite a replacement owner
          </Button>
        )}
        {owner.kind === 'None' && blocked && (
          <p>{company.status === 'Suspended' ? 'Reactivate the company before inviting its owner.' : 'Its last day has passed. Change the last day before inviting its owner.'}</p>
        )}
        {owner.kind === 'None' && !blocked && (
          <>
            <p>The owner sets up the company&apos;s members. You can invite only the first owner; after that, its owners invite people.</p>
            <OwnerInviteForm companyId={company.id} onDone={(next) => onDone(next, sent.title, sent.text)} onConflict={onConflict} />
          </>
        )}
      </CardContent>
      {replacing && (
        <ReplacementDialog
          company={company}
          onClose={() => setReplacing(false)}
          onDone={(next) => {
            setReplacing(false)
            setFailure(undefined)
            onDone(next, replaced.title, replaced.text)
          }}
          onMailFailed={(error) => {
            setReplacing(false)
            setFailure(error)
          }}
          onStale={() => {
            setReplacing(false)
            onStale()
          }}
        />
      )}
      {revoking && owner.email && (
        <ActionDialog
          title="Revoke invitation"
          description={`Revoke the invitation for ${owner.email}? The link in their email stops working.${owner.kind === 'None' || owner.kind === 'Pending' ? ' You can invite the owner again.' : ''}`}
          confirmLabel="Revoke invitation"
          busyLabel="Revoking…"
          tone="danger"
          action={async () => {
            revoked.current = await revokeOwnerInvitation(company.id)
          }}
          onClose={() => setRevoking(false)}
          onDone={() => {
            setRevoking(false)
            if (revoked.current) onDone(revoked.current, 'Invitation revoked', 'The link in the email no longer works. You can invite the owner again.')
          }}
        />
      )}
    </Card>
  )
}
