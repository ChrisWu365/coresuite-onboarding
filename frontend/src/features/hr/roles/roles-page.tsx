import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Plus, ShieldUser } from 'lucide-react'
import { useState } from 'react'
import { membersQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { DeleteRoleDialog } from './delete-role-dialog'
import { RoleSheet, type OpenSheet } from './role-sheet'
import { listRoles, rolesQueryKey, type Role } from './roles-api'
import { RolesTable } from './roles-table'

const done = {
  created: { title: 'Role created', text: 'You can choose it on the Members page now.' },
  changed: { title: 'Role changed', text: 'It applies to the next request of its members.' },
  deleted: { title: 'Role deleted', text: 'The history keeps its name.' },
}
type Notice = keyof typeof done | 'gone'

/** AC-35.1: the custom roles of the company and the system roles every company has. */
export function RolesPage() {
  const queryClient = useQueryClient()
  const roles = useQuery({ queryKey: rolesQueryKey, queryFn: listRoles })
  const [sheet, setSheet] = useState<OpenSheet>()
  const [deleting, setDeleting] = useState<Role>()
  // Kept in the page, which stays mounted, so the message outlives the sheet or dialog it came from.
  const [notice, setNotice] = useState<Notice>()

  function open(next: OpenSheet) {
    setNotice(undefined)
    setSheet(next)
  }

  function finish(result: Notice) {
    setSheet(undefined)
    setDeleting(undefined)
    setNotice(result)
  }

  function deleted(result: 'deleted' | 'gone') {
    finish(result)
    void queryClient.invalidateQueries({ queryKey: rolesQueryKey })
    void queryClient.invalidateQueries({ queryKey: membersQueryKey })
  }

  async function reload(id: string, revision: number) {
    const fresh = await roles.refetch()
    // A failed refetch keeps the alert, with its Reload, on screen.
    if (fresh.isError) return
    const role = fresh.data?.roles.find((other) => other.id === id)
    if (!role) return finish('gone')
    setSheet(role.editable ? { kind: 'edit', role, revision: revision + 1 } : { kind: 'view', role })
  }

  const list = roles.data
  const custom = list?.roles.filter((role) => !role.isSystem) ?? []
  const actions = (rows: readonly Role[]) => ({
    roles: rows,
    total: list?.permissions.length ?? 0,
    onView: (role: Role) => open({ kind: 'view', role }),
    onEdit: (role: Role) => open({ kind: 'edit', role, revision: 0 }),
    onDelete: (role: Role) => {
      setNotice(undefined)
      setDeleting(role)
    },
  })

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Roles"
        actions={
          list && (
            <Button onClick={() => open({ kind: 'create' })}>
              <Plus className="size-4" />
              New role
            </Button>
          )
        }
      />
      {notice && notice !== 'gone' && (
        <Alert tone="success" title={done[notice].title}>
          {done[notice].text}
        </Alert>
      )}
      {notice === 'gone' && (
        <Alert tone="danger" title="That role was deleted meanwhile">
          The list below shows the current state.
        </Alert>
      )}
      {roles.isPending && <Loading>Loading roles…</Loading>}
      {roles.isError && !list && <LoadError message="Could not load the roles." onRetry={() => void roles.refetch()} />}
      {list && (
        <>
          <Card>
            <CardHeader title="Custom roles" />
            {custom.length === 0 ? (
              <EmptyState icon={ShieldUser} title="No custom roles yet" description="Make a role for a job that the system roles do not fit, such as Payroll or Site supervisor." />
            ) : (
              <RolesTable {...actions(custom)} />
            )}
          </Card>
          <Card>
            <CardHeader title="System roles" actions={<span className="text-[13px] text-muted-foreground">Every company has these. They cannot be changed.</span>} />
            <RolesTable {...actions(list.roles.filter((role) => role.isSystem))} />
          </Card>
          {sheet && (
            <RoleSheet
              open={sheet}
              infos={list.permissions}
              onClose={() => setSheet(undefined)}
              onSaved={() => finish(sheet.kind === 'edit' ? 'changed' : 'created')}
              onGone={() => deleted('gone')}
              onReload={() => sheet.kind === 'edit' && void reload(sheet.role.id, sheet.revision)}
            />
          )}
          {deleting && <DeleteRoleDialog role={deleting} onClose={() => setDeleting(undefined)} onDone={() => deleted('deleted')} onGone={() => deleted('gone')} />}
        </>
      )}
    </div>
  )
}
