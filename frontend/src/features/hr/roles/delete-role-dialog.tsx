import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { RolesApiError } from '@/api/roles-api-error'
import { ActionDialog } from '@/components/ui/action-dialog'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { deleteRole, rolesQueryKey, type Role } from './roles-api'

type Props = Readonly<{ role: Role; onClose: () => void; onDone: () => void; onGone: () => void }>

const inUseText = (members: number, invitations: number) =>
  `${members} ${members === 1 ? 'member has' : 'members have'} this role and ${invitations} ${invitations === 1 ? 'invitation offers' : 'invitations offer'} it. ` +
  'Give them another role first, or revoke the invitation.'

/** AC-35.9: a role in use cannot be deleted; both numbers are said, also when the list did not know yet. */
export function DeleteRoleDialog({ role, onClose, onDone, onGone }: Props) {
  const queryClient = useQueryClient()
  const [use, setUse] = useState({ members: Number(role.memberCount), invitations: Number(role.pendingInvitationCount) })

  if (use.members + use.invitations > 0) {
    return (
      <Dialog open onOpenChange={(open) => !open && onClose()}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Delete role</DialogTitle>
            <DialogDescription className="sr-only">This role cannot be deleted.</DialogDescription>
          </DialogHeader>
          <Alert tone="danger" title={`${role.name} is in use`}>
            {inUseText(use.members, use.invitations)}
          </Alert>
          <DialogFooter>
            <Button type="button" variant="secondary" onClick={onClose}>
              Close
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    )
  }

  async function remove() {
    try {
      await deleteRole(role.id)
    } catch (error) {
      if (error instanceof RolesApiError && error.status === 404) onGone()
      if (error instanceof RolesApiError && error.reason === 'role_in_use') {
        setUse({ members: error.memberCount, invitations: error.pendingInvitationCount })
        void queryClient.invalidateQueries({ queryKey: rolesQueryKey })
      }
      throw error
    }
  }

  return (
    <ActionDialog
      title="Delete role"
      description={`Delete ${role.name}? Nobody has this role. The history keeps its name.`}
      confirmLabel="Delete role"
      busyLabel="Deleting…"
      tone="danger"
      action={remove}
      onClose={onClose}
      onDone={onDone}
    />
  )
}
