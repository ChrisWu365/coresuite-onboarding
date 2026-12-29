import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { useState, type ReactNode } from 'react'
import { meQueryOptions } from '@/api/me-api'
import { PageHeader } from '@/components/layout/page-header'
import { PlatformRefused } from '@/components/layout/platform-refused'
import { usePageTitle } from '@/components/layout/use-page-title'
import { Alert } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader } from '@/components/ui/card'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { PlatformApiError } from '@/api/platform-api-error'
import { formatNzDate } from '@/features/hr/shared/format-date-time'
import { CancelDeletionDialog } from './cancel-deletion-dialog'
import { DeleteCompanyCard } from './delete-company-card'
import { DeleteCompanyDialog } from './delete-company-dialog'
import type { DialogProps } from './dialog-props'
import { EmailSettingsCard } from './email-settings-card'
import { ExpiryDialog } from './expiry-dialog'
import { LeavingNotice } from './leaving-notice'
import { MembersCard } from './members-card'
import { OwnerCard } from './owner-card'
import { companiesKey, companyKey, getCompany, type TenantDetail, type TenantStatus } from './platform-api'
import { RenameDialog } from './rename-dialog'
import { StatusDialog } from './status-dialog'
import { TenantBadges, lastDayText } from './tenant-badges'

type Notice = { kind: 'done'; title: string; text: string } | { kind: 'stale' }

// What the page says once a status change has worked (AC-34.10).
const statusDone: Partial<Record<TenantStatus, string>> = {
  Suspended: ' is suspended. Its members and portal links are blocked from their next request.',
  Active: ' is active. Its data is unchanged.',
  PastDue: ' is marked as past due. Its members see a payment warning.',
}

type DialogKind = 'rename' | 'status' | 'expiry' | 'delete' | 'cancelDeletion'

/** AC-34.8 to AC-34.14: one company with its summary, its owner and the changes the administrator may make. */
export function CompanyPage({ tenantId, created }: Readonly<{ tenantId: string; created: boolean }>) {
  const queryClient = useQueryClient()
  const company = useQuery({ queryKey: companyKey(tenantId), queryFn: () => getCompany(tenantId) })
  const [open, setOpen] = useState<DialogKind>()
  // Kept in the page, which stays mounted, so the message outlives the dialog it came from.
  const [notice, setNotice] = useState<Notice | undefined>(created ? { kind: 'done', title: 'Company created', text: 'Invite its owner to get started.' } : undefined)

  // Until the company has loaded (or if it cannot), the tab names the kind of page; then the header's title takes over.
  usePageTitle(company.data ? undefined : 'Company')

  if (company.error instanceof PlatformApiError && company.error.refused) return <PlatformRefused />
  const current = company.data

  // Every change answers with the company as it now is (a new version too), so the page needs no second read.
  function done(next: TenantDetail, title: string, text: string) {
    queryClient.setQueryData(companyKey(next.id), next)
    void queryClient.invalidateQueries({ queryKey: companiesKey, exact: true })
    // AC-45.11: it may be a company of the administrator's own (name, status, last day). Not awaited: the change is made
    // whatever this read says, and a workspace opened before it has answered waits for it (`TenantGate`).
    void queryClient.invalidateQueries({ queryKey: meQueryOptions.queryKey })
    setOpen(undefined)
    setNotice({ kind: 'done', title, text })
  }
  const reload = () => {
    setNotice(undefined)
    void company.refetch()
  }
  const conflict = () => void company.refetch()
  const stale = () => {
    setOpen(undefined)
    setNotice({ kind: 'stale' })
  }

  const onDialogDone = (next: TenantDetail) => {
    const [title, text] = doneText(open, next)
    done(next, title, text)
  }
  // AC-60.8: while a company is leaving, the server refuses the other changes, so none is offered.
  const leaving = current?.status === 'Leaving'

  return (
    <div className="flex flex-col gap-6">
      {notice?.kind === 'stale' && (
        <Alert
          tone="danger"
          title="This company was changed by someone else"
          action={
            <Button variant="secondary" onClick={reload}>
              Reload
            </Button>
          }
        >
          Reload to see the current details.
        </Alert>
      )}
      {notice?.kind === 'done' && <Alert tone="success" title={notice.title}>{notice.text}</Alert>}
      {current?.deletion && leaving && <LeavingNotice deletion={current.deletion} onCancel={() => setOpen('cancelDeletion')} />}
      {company.isPending && <Loading>Loading the company…</Loading>}
      {company.isError && (
        <LoadError message={company.error.message} onRetry={(company.error as PlatformApiError).status === 404 ? undefined : () => void company.refetch()} />
      )}
      {current && (
        <>
          <PageHeader
            breadcrumb={[<Link key="list" to="/platform" className="hover:underline">Companies</Link>, current.name]}
            title={current.name}
            meta={<TenantBadges company={current} />}
            actions={
              !leaving && (
                <>
                  <Button variant="secondary" onClick={() => setOpen('rename')}>Rename</Button>
                  <Button variant="secondary" onClick={() => setOpen('status')}>Change status</Button>
                  <Button variant="secondary" onClick={() => setOpen('expiry')}>Change last day</Button>
                </>
              )
            }
          />
          <div className="grid items-start gap-5 [grid-template-columns:repeat(auto-fit,minmax(min(100%,420px),1fr))]">
            <Summary company={current} />
            {!leaving && <OwnerCard company={current} onDone={done} onConflict={conflict} onStale={stale} />}
          </div>
          <MembersCard company={current} />
          {!leaving && <EmailSettingsCard company={current} onDone={done} onStale={stale} />}
          {!leaving && <DeleteCompanyCard canBeDeleted={current.canBeDeleted} onDelete={() => setOpen('delete')} />}
          {open && <OpenDialog kind={open} company={current} onClose={() => setOpen(undefined)} onDone={onDialogDone} onStale={stale} />}
        </>
      )}
    </div>
  )
}

// What the page says once the change of a dialog has worked.
function doneText(kind: DialogKind | undefined, next: TenantDetail): [string, string] {
  switch (kind) {
    case 'rename':
      return ['Company renamed', 'Its members see the new name from their next page.']
    case 'expiry':
      return ['Last day changed', 'It applies at once.']
    case 'delete':
      return ['The company is closed', `${next.deletion ? `Its data is deleted on ${formatNzDate(next.deletion.dueAt)}. ` : ''}We email its members.`]
    case 'cancelDeletion':
      return ['The deletion is cancelled', `${next.name} is ${next.hasAccess ? 'open again, ' : ''}as it was before.`]
    default:
      return ['Status changed', next.name + (statusDone[next.status] ?? '')]
  }
}

function Summary({ company }: Readonly<{ company: TenantDetail }>) {
  const facts: [string, ReactNode][] = [
    ['Status', <TenantBadges key="status" company={company} />],
    ['Last day', lastDayText(company.expiresOn)],
    ['Created', formatNzDate(company.createdAt)],
    ['Members', Number(company.activeMembers)],
  ]
  return (
    <Card>
      <CardHeader title="Summary" />
      <CardContent>
        <dl className="grid grid-cols-2 gap-x-6 gap-y-4">
          {facts.map(([label, value]) => (
            <div key={label} className="flex flex-col gap-1">
              <dt className="text-xs text-muted-foreground">{label}</dt>
              <dd className="font-medium text-foreground">{value}</dd>
            </div>
          ))}
        </dl>
      </CardContent>
    </Card>
  )
}

function OpenDialog({ kind, ...props }: DialogProps & Readonly<{ kind: DialogKind }>) {
  if (kind === 'rename') return <RenameDialog {...props} />
  if (kind === 'status') return <StatusDialog {...props} />
  if (kind === 'delete') return <DeleteCompanyDialog {...props} />
  if (kind === 'cancelDeletion') return <CancelDeletionDialog {...props} />
  return <ExpiryDialog {...props} />
}
