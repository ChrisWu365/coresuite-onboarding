import { Button } from '@/components/ui/button'
import { Chip } from '@/components/ui/chip'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { EmptyCell } from '@/features/hr/shared/empty-cell'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { lockedReason } from './member-rules'
import type { Invitation, MemberRole, SiteChoice } from './members-api'
import { SeesCell } from './sees-cell'

type Props = Readonly<{
  invitations: readonly Invitation[]
  roles: readonly MemberRole[]
  sites: readonly SiteChoice[]
  /** The id of the Owner role, to word why a row is locked. */
  ownerRoleId: string | undefined
  /** Without `members.invite` there is no actions column (AC-31.15). */
  onResend: ((invitation: Invitation) => void) | undefined
  onRevoke: ((invitation: Invitation) => void) | undefined
}>

/** AC-33.15: email, role, who invited, and the expiry or "Expired". An invitation for a role the caller may not give is locked to them. */
export function InvitationsTable({ invitations, roles, sites, ownerRoleId, onResend, onRevoke }: Props) {
  const actions = onResend && onRevoke
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Email</TableHead>
          <TableHead>Role</TableHead>
          <TableHead>Sees</TableHead>
          <TableHead>Invited by</TableHead>
          <TableHead>Expires</TableHead>
          {actions && (
            <TableHead>
              <span className="sr-only">Actions</span>
            </TableHead>
          )}
        </TableRow>
      </TableHeader>
      <TableBody>
        {invitations.map((invitation) => {
          const locked = roles.find((role) => role.id === invitation.roleId)?.assignable === false
          return (
            <TableRow key={invitation.id}>
              <TableCell className="font-medium whitespace-normal text-foreground [overflow-wrap:anywhere]">{invitation.email}</TableCell>
              <TableCell>
                <Chip>{invitation.roleName}</Chip>
              </TableCell>
              <TableCell>
                <SeesCell siteLimited={invitation.siteLimited} siteIds={invitation.siteIds} sites={sites} />
              </TableCell>
              <TableCell className="whitespace-normal [overflow-wrap:anywhere]">{invitation.invitedByEmail || <EmptyCell />}</TableCell>
              <TableCell>{invitation.expired ? <StatusBadge kind="invitation" status="Expired" /> : formatNzDate(invitation.expiresAt)}</TableCell>
              {actions && (
                <TableCell>
                  <div className="flex items-center justify-end gap-1">
                    {locked && <span className="text-[13px] text-muted-foreground">{lockedReason(invitation.roleId === ownerRoleId)}</span>}
                    {!locked && (
                      <>
                        <Button variant="ghost" size="sm" aria-label={`Resend invitation to ${invitation.email}`} onClick={() => onResend(invitation)}>
                          Resend
                        </Button>
                        <Button variant="ghost" size="sm" aria-label={`Revoke invitation for ${invitation.email}`} onClick={() => onRevoke(invitation)}>
                          Revoke
                        </Button>
                      </>
                    )}
                  </div>
                </TableCell>
              )}
            </TableRow>
          )
        })}
      </TableBody>
    </Table>
  )
}
