import type { Invitation, Member, MembersList } from './members-api'
import { ChangeRoleDialog } from './change-role-dialog'
import { InviteDialog } from './invite-dialog'
import { LimitSitesDialog } from './limit-sites-dialog'
import { RemoveMemberDialog, ResendInvitationDialog, RevokeInvitationDialog } from './member-confirm-dialogs'
import { callerIsOwner } from './member-rules'

/** The dialog that is open: at most one, and the row it is about. */
export type OpenDialog =
  | { kind: 'invite' }
  | { kind: 'change' | 'remove' | 'limit'; member: Member }
  | { kind: 'revoke' | 'resend'; invitation: Invitation }

type Props = Readonly<{
  open: OpenDialog | undefined
  list: MembersList
  company: string
  onClose: () => void
  /** The action worked: the page closes the dialog, refreshes and says so. */
  onDone: (open: OpenDialog) => void
  /** A 409 on resend or revoke: the invitation changed meanwhile (AC-33.6). */
  onChanged: () => void
}>

export function MembersDialogs({ open, list, company, onClose, onDone, onChanged }: Props) {
  if (!open) return null
  const done = () => onDone(open)
  const owner = callerIsOwner(list.members)
  switch (open.kind) {
    case 'invite':
      return <InviteDialog roles={list.roles} sites={list.sites} callerIsOwner={owner} onClose={onClose} onDone={done} />
    case 'change':
      return <ChangeRoleDialog member={open.member} roles={list.roles} sites={list.sites} callerIsOwner={owner} onClose={onClose} onDone={done} />
    case 'limit':
      return <LimitSitesDialog member={open.member} roles={list.roles} sites={list.sites} onClose={onClose} onDone={done} />
    case 'remove':
      return <RemoveMemberDialog member={open.member} company={company} onClose={onClose} onDone={done} />
    case 'revoke':
      return <RevokeInvitationDialog invitation={open.invitation} onClose={onClose} onDone={done} onConflict={onChanged} />
    case 'resend':
      return <ResendInvitationDialog invitation={open.invitation} onClose={onClose} onDone={done} onConflict={onChanged} />
  }
}
