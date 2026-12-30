import { Button } from '@/components/ui/button'
import { Chip } from '@/components/ui/chip'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { isLastOwner, lockedReason } from './member-rules'
import type { Member, SiteChoice } from './members-api'
import { SeesCell } from './sees-cell'

type Props = Readonly<{
  members: readonly Member[]
  sites: readonly SiteChoice[]
  onLimit: ((member: Member) => void) | undefined
  /** Without `members.manage` there is no actions column (AC-31.15). */
  onChangeRole: ((member: Member) => void) | undefined
  onRemove: ((member: Member) => void) | undefined
}>

/** AC-33.15: email, role and since when; the caller is marked "You", the only Owner "Last owner" (AC-33.17), a row the server calls not `changeable` offers no action (AC-33.4, AC-35.22). */
export function MembersTable({ members, sites, onLimit, onChangeRole, onRemove }: Props) {
  const actions = onChangeRole && onRemove
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Email</TableHead>
          <TableHead>Role</TableHead>
          <TableHead>Sees</TableHead>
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
          const locked = !member.changeable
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
              <TableCell>
                <SeesCell siteLimited={member.siteLimited} siteIds={member.siteIds} sites={sites} />
              </TableCell>
              <TableCell>{formatNzDate(member.since)}</TableCell>
              {actions && (
                <TableCell>
                  <div className="flex items-center justify-end gap-1">
                    {locked && <span className="text-[13px] text-muted-foreground">{lockedReason(member.isOwner)}</span>}
                    {!locked && !last && (
                      <>
                        {member.limitable && (
                          <Button variant="ghost" size="sm" aria-label={`Limit sites of ${member.email}`} onClick={() => onLimit?.(member)}>
                            Limit to sites
                          </Button>
                        )}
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
