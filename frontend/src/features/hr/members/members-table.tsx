import { Button } from '@/components/ui/button'
import { Chip } from '@/components/ui/chip'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { isLastOwner, isLockedFor } from './member-rules'
import type { Member } from './members-api'

type Props = Readonly<{
  members: readonly Member[]
  /** Without `members.manage` there is no actions column (AC-31.15). */
  onChangeRole: ((member: Member) => void) | undefined
  onRemove: ((member: Member) => void) | undefined
}>

/** AC-33.15: email, role and since when; the caller is marked "You", the only Owner "Last owner" (AC-33.17), an Owner's row is locked to a non-Owner (AC-33.4). */
export function MembersTable({ members, onChangeRole, onRemove }: Props) {
  const actions = onChangeRole && onRemove
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Email</TableHead>
          <TableHead>Role</TableHead>
          <TableHead>Member since</TableHead>
          {actions && (
            <TableHead>
              <span className="sr-only">Actions</span>
            </TableHead>
          )}
        </TableRow>
      </TableHeader>
      <TableBody>
        {members.map((member) => {
          const last = isLastOwner(member, members)
          const locked = isLockedFor(member, members)
          return (
            <TableRow key={member.userId}>
              <TableCell className="font-medium text-foreground">
                <span className="flex flex-wrap items-center gap-2 whitespace-normal [overflow-wrap:anywhere]">
                  {member.email}
                  {member.isYou && <Chip>You</Chip>}
                  {last && <StatusBadge kind="member" status="LastOwner" />}
                </span>
              </TableCell>
              <TableCell>
                <Chip>{member.roleName}</Chip>
              </TableCell>
              <TableCell>{formatNzDate(member.since)}</TableCell>
              {actions && (
                <TableCell>
                  <div className="flex items-center justify-end gap-1">
                    {locked && <span className="text-[13px] text-muted-foreground">Owner only</span>}
                    {!locked && !last && (
                      <>
                        <Button variant="ghost" size="sm" aria-label={`Change role of ${member.email}`} onClick={() => onChangeRole(member)}>
                          Change role
                        </Button>
                        <Button variant="ghost" size="sm" aria-label={`Remove ${member.email}`} onClick={() => onRemove(member)}>
                          Remove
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
