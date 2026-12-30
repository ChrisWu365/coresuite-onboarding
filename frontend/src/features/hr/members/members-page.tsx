import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Mail, Plus } from 'lucide-react'
import { useState } from 'react'
import { membersQueryKey } from '@/api/query-keys'
import { meQueryOptions } from '@/api/me-api'
import { PageHeader } from '@/components/layout/page-header'
import { useTenants } from '@/components/layout/tenant-context'
import { useCan } from '@/components/layout/use-can'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { InvitationsTable } from './invitations-table'
import { listMembers } from './members-api'
import { MembersDialogs, type OpenDialog } from './members-dialogs'
import { MembersTable } from './members-table'

type Notice = { kind: 'done'; title: string; text: string } | { kind: 'changed' }

// What the page says after each action (AC-33.1, AC-33.5, AC-33.6, AC-33.16).
const done: Record<OpenDialog['kind'], Omit<Extract<Notice, { kind: 'done' }>, 'kind'>> = {
  invite: { title: 'Invitation sent', text: 'The email with the link went to the new member. It works for 7 days.' },
  change: { title: 'Role changed', text: 'It applies to their next request.' },
  limit: { title: 'Saved', text: 'It applies to their next request.' },
  remove: { title: 'Member removed', text: 'They can no longer open this company. Their account and other companies are unchanged.' },
  revoke: { title: 'Invitation revoked', text: 'The link in the email no longer works.' },
  resend: { title: 'Invitation resent', text: 'The earlier link stops working. The new one lasts 7 days.' },
}

/** AC-33.15: the members and the open invitations of the company, with the actions the role allows. */
export function MembersPage() {
  const queryClient = useQueryClient()
  const members = useQuery({ queryKey: membersQueryKey, queryFn: listMembers })
  const canInvite = useCan('members.invite')
  const canManage = useCan('members.manage')
  const company = useTenants()?.active.name ?? 'this company'
  const [open, setOpen] = useState<OpenDialog>()
  // Kept in the page, which stays mounted, so the message outlives the dialog it came from.
  const [notice, setNotice] = useState<Notice>()

  const refresh = () => void queryClient.invalidateQueries({ queryKey: membersQueryKey })
  const close = () => setOpen(undefined)

  function finish(finished: OpenDialog) {
    close()
    setNotice({ kind: 'done', ...done[finished.kind] })
    refresh()
    // Changing your own role changes what the menu and the pages allow.
    if (finished.kind === 'change' && finished.member.isYou) void queryClient.invalidateQueries({ queryKey: meQueryOptions.queryKey })
  }

  function changedMeanwhile() {
    close()
    setNotice({ kind: 'changed' })
    refresh()
  }

  const list = members.data
  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Members"
        actions={
          canInvite &&
          list && (
            <Button onClick={() => setOpen({ kind: 'invite' })}>
              <Plus className="size-4" />
              Invite member
            </Button>
          )
        }
      />
      {notice?.kind === 'done' && <Alert tone="success" title={notice.title}>{notice.text}</Alert>}
      {notice?.kind === 'changed' && (
        <Alert tone="danger" title="That invitation changed while you were working">
          It was accepted or revoked, so it can no longer be resent or revoked. The lists below show the current state.
        </Alert>
      )}
      {members.isPending && <Loading>Loading members…</Loading>}
      {members.isError && <LoadError message="Could not load the members." onRetry={() => void members.refetch()} />}
      {list && (
        <>
          <Card>
            <CardHeader title="Members" actions={<span className="text-[13px] text-muted-foreground">{list.members.length} {list.members.length === 1 ? 'member' : 'members'}</span>} />
            <MembersTable
              members={list.members}
              sites={list.sites}
              onLimit={canManage ? (member) => setOpen({ kind: 'limit', member }) : undefined}
              onChangeRole={canManage ? (member) => setOpen({ kind: 'change', member }) : undefined}
              onRemove={canManage ? (member) => setOpen({ kind: 'remove', member }) : undefined}
            />
          </Card>
          <Card>
            <CardHeader title="Invitations" />
            {list.invitations.length === 0 ? (
              <EmptyState icon={Mail} title="No open invitations" description="People you invite appear here until they accept." />
            ) : (
              <InvitationsTable
                invitations={list.invitations}
                roles={list.roles}
                sites={list.sites}
                ownerRoleId={list.members.find((member) => member.isOwner)?.roleId}
                onResend={canInvite ? (invitation) => setOpen({ kind: 'resend', invitation }) : undefined}
                onRevoke={canInvite ? (invitation) => setOpen({ kind: 'revoke', invitation }) : undefined}
              />
            )}
          </Card>
          <MembersDialogs open={open} list={list} company={company} onClose={close} onDone={finish} onChanged={changedMeanwhile} />
        </>
      )}
    </div>
  )
}
