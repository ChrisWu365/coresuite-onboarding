import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Chip } from '@/components/ui/chip'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { listMembers, membersKey, type PlatformMember, type TenantDetail } from './platform-api'
import { ResetTwoFactorDialog } from './reset-two-factor-dialog'

/** AC-34.24: the company's members with their role and two-factor state; "Reset two-factor" only where there is something to reset, never on the administrator's own row. */
export function MembersCard({ company }: Readonly<{ company: TenantDetail }>) {
  const queryClient = useQueryClient()
  const members = useQuery({ queryKey: membersKey(company.id), queryFn: () => listMembers(company.id) })
  const [resetting, setResetting] = useState<PlatformMember>()
  // Kept here, in the card that stays mounted, so the message outlives the dialog it came from.
  const [done, setDone] = useState<string>()
  const rows = members.data

  return (
    <Card>
      <CardHeader title="Members" actions={rows && <span className="text-[13px] text-muted-foreground">{rows.length === 1 ? '1 member' : `${rows.length} members`}</span>} />
      {done && <Alert tone="success" title="Two-factor reset" className="m-4">{done}</Alert>}
      {members.isPending && <Loading>Loading the members…</Loading>}
      {members.isError && <LoadError message={members.error.message} onRetry={() => void members.refetch()} />}
      {rows?.length === 0 && <EmptyState title="No members yet" />}
      {rows && rows.length > 0 && (
        <Table>
          <TableHeader>
            <TableRow className="hover:bg-transparent">
              <TableHead>Email</TableHead>
              <TableHead>Role</TableHead>
              <TableHead>Two-factor</TableHead>
              <TableHead>
                <span className="sr-only">Actions</span>
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map((member) => (
              <TableRow key={member.userId}>
                <TableCell className="font-medium text-foreground">
                  <span className="flex flex-wrap items-center gap-2 whitespace-normal [overflow-wrap:anywhere]">
                    {member.email}
                    {member.isYou && <Chip>You</Chip>}
                  </span>
                </TableCell>
                <TableCell>{member.roleName}</TableCell>
                <TableCell>
                  <StatusBadge kind="twoFactor" status={member.twoFactorEnabled ? 'SetUp' : 'NotSetUp'} />
                </TableCell>
                <TableCell className="text-right">
                  {member.twoFactorEnabled && !member.isYou && (
                    <Button variant="ghost" size="sm" aria-label={`Reset two-factor for ${member.email}`} onClick={() => setResetting(member)}>
                      Reset two-factor
                    </Button>
                  )}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      {resetting && (
        <ResetTwoFactorDialog
          companyId={company.id}
          member={resetting}
          onClose={() => setResetting(undefined)}
          onDone={() => {
            setDone(`${resetting.email} sets it up again at their next sign-in.`)
            setResetting(undefined)
            void queryClient.invalidateQueries({ queryKey: membersKey(company.id), exact: true })
          }}
        />
      )}
    </Card>
  )
}
