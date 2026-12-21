import { ActionDialog } from '@/components/ui/action-dialog'
import { removeMember, resendInvitation, revokeInvitation, type Invitation, type Member } from './members-api'

type Shared = Readonly<{ onClose: () => void; onDone: () => void }>

/** AC-33.16: danger dialog. A 409 `last_owner` (AC-33.17) stays in it. */
export function RemoveMemberDialog({ member, company, ...rest }: Shared & Readonly<{ member: Member; company: string }>) {
  return (
    <ActionDialog
      title="Remove member"
      description={`Remove ${member.email} from ${company}? They can no longer open this company. Their account and other companies are unchanged.`}
      confirmLabel="Remove member"
      busyLabel="Removing…"
      tone="danger"
      action={() => removeMember(member.userId)}
      {...rest}
    />
  )
}

/** AC-33.6: a 409 means it was accepted or revoked meanwhile, so the page closes the dialog and says so. */
export function RevokeInvitationDialog({ invitation, onConflict, ...rest }: Shared & Readonly<{ invitation: Invitation; onConflict: () => void }>) {
  return (
    <ActionDialog
      title="Revoke invitation"
      description={`Revoke the invitation for ${invitation.email}? The link in their email stops working.`}
      confirmLabel="Revoke invitation"
      busyLabel="Revoking…"
      tone="danger"
      action={() => revokeInvitation(invitation.id)}
      onConflict={onConflict}
      {...rest}
    />
  )
}

/** AC-33.5: a new link for 7 days; a 502 keeps the earlier link working and is shown here. */
export function ResendInvitationDialog({ invitation, onConflict, ...rest }: Shared & Readonly<{ invitation: Invitation; onConflict: () => void }>) {
  return (
    <ActionDialog
      title="Resend invitation"
      description={`Send ${invitation.email} a new email with a new link, valid for 7 days. The earlier link stops working.`}
      confirmLabel="Resend invitation"
      busyLabel="Sending the invitation…"
      action={() => resendInvitation(invitation.id)}
      onConflict={onConflict}
      {...rest}
    />
  )
}
