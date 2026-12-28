import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import type { Role } from './roles-api'

type Props = Readonly<{
  roles: readonly Role[]
  /** How many permissions exist: a role with all of them holds "Everything". */
  total: number
  onView: (role: Role) => void
  onEdit: (role: Role) => void
  onDelete: (role: Role) => void
}>

function use(role: Role) {
  const members = Number(role.memberCount)
  const invited = Number(role.pendingInvitationCount)
  if (!members && !invited) return 'Not in use'
  const held = `${members} ${members === 1 ? 'member' : 'members'}`
  return invited ? `${held}, ${invited} invited` : held
}

/** AC-35.1: each role with its permissions and use. A system role is only viewed; a custom one is changed by who holds all of it (AC-35.19). */
export function RolesTable({ roles, total, onView, onEdit, onDelete }: Props) {
  return (
    <Table>
      <TableHeader>
        <TableRow className="hover:bg-transparent">
          <TableHead>Role</TableHead>
          <TableHead>Permissions</TableHead>
          <TableHead>In use</TableHead>
          <TableHead>
            <span className="sr-only">Actions</span>
          </TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {roles.map((role) => (
          <TableRow key={role.id}>
            <TableCell className="font-medium whitespace-normal text-foreground [overflow-wrap:anywhere]">{role.name}</TableCell>
            <TableCell>{role.permissions.length === total ? 'Everything' : `${role.permissions.length} of ${total} permissions`}</TableCell>
            <TableCell>{use(role)}</TableCell>
            <TableCell>
              <div className="flex items-center justify-end gap-1">
                {role.editable ? (
                  <>
                    <Button variant="ghost" size="sm" aria-label={`Edit ${role.name}`} onClick={() => onEdit(role)}>
                      Edit
                    </Button>
                    <Button variant="ghost" size="sm" aria-label={`Delete ${role.name}`} onClick={() => onDelete(role)}>
                      Delete
                    </Button>
                  </>
                ) : (
                  <>
                    {!role.isSystem && <span className="text-[13px] text-muted-foreground">Has permissions you do not hold</span>}
                    <Button variant="ghost" size="sm" aria-label={`View ${role.name}`} onClick={() => onView(role)}>
                      View
                    </Button>
                  </>
                )}
              </div>
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
