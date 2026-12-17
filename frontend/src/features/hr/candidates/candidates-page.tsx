import { useQuery } from '@tanstack/react-query'
import { Plus, Users } from 'lucide-react'
import { useMemo, useState } from 'react'
import { candidatesQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Input } from '@/components/ui/input'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { statusLabel } from '@/features/hr/shared/status-badge'
import { CandidateFormSheet } from './candidate-form-sheet'
import { filterCandidates } from './candidate-filter'
import { candidateStatuses, listCandidates, type Candidate, type CandidateStatus } from './candidates-api'
import { CandidatesTable } from './candidates-table'

const noCandidates: Candidate[] = []
const messageClass = 'p-12 text-center text-sm text-muted-foreground'
const allKey = 'all'
// AC-22.12: work that waits for the admin shows its count in the warning tone.
const adminWork: ReadonlySet<CandidateStatus> = new Set(['PendingReview', 'ReadyForActivation'])

type Props = Readonly<{
  /** The selected tab from the URL; undefined = All, the default. */
  status: CandidateStatus | undefined
  onStatusChange: (status: CandidateStatus | undefined) => void
}>

export function CandidatesPage({ status, onStatusChange }: Props) {
  const [search, setSearch] = useState('')
  const [creating, setCreating] = useState(false)
  const canManage = useCan('candidates.manage')

  // One unfiltered query: the tab and the search are applied below, so switching never refetches.
  const candidates = useQuery({ queryKey: [...candidatesQueryKey, 'all'], queryFn: () => listCandidates() })
  const all = candidates.data ?? noCandidates
  const { rows, counts } = useMemo(() => filterCandidates(all, { status, search }), [all, status, search])

  const tabs: StatusTab[] = [
    { key: allKey, label: 'All', count: candidates.data ? counts.all : undefined },
    ...candidateStatuses.map((s) => ({
      key: s,
      label: statusLabel('candidate', s),
      count: candidates.data ? counts[s] : undefined,
      tone: adminWork.has(s) ? ('warning' as const) : undefined,
    })),
  ]

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Candidates"
        meta={candidates.data && <span className="text-heading text-muted-foreground tabular-nums">{all.length}</span>}
        actions={
          canManage && (
            <Button onClick={() => setCreating(true)}>
              <Plus className="size-4" />
              New candidate
            </Button>
          )
        }
      />

      <Card>
        <div className="flex flex-wrap items-center gap-x-4 border-b border-border px-4">
          <StatusTabs tabs={tabs} value={status ?? allKey} onChange={(key) => onStatusChange(candidateStatuses.find((s) => s === key))} />
          <Input
            type="search"
            aria-label="Search candidates"
            placeholder="Search name, email or position"
            className="my-2 ml-auto w-64 max-w-full"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
        </div>

        <CandidatesContent
          loading={candidates.isPending}
          failed={candidates.isError}
          onRetry={() => void candidates.refetch()}
          total={all.length}
          visible={rows}
          filtered={status !== undefined}
          searching={search.trim() !== ''}
          onCreate={canManage ? () => setCreating(true) : undefined}
        />
      </Card>

      <CandidateFormSheet open={creating} onClose={() => setCreating(false)} />
    </div>
  )
}

type ContentProps = Readonly<{
  loading: boolean
  failed: boolean
  onRetry: () => void
  total: number
  visible: Candidate[]
  filtered: boolean
  searching: boolean
  onCreate: (() => void) | undefined
}>

function CandidatesContent({ loading, failed, onRetry, total, visible, filtered, searching, onCreate }: ContentProps) {
  if (loading) return <Loading>Loading candidates…</Loading>
  if (failed) {
    return <LoadError message="Could not load the candidates. Reload the page to try again." onRetry={onRetry} />
  }
  if (total === 0) {
    return (
      <EmptyState
        icon={Users}
        title="No candidates yet"
        description={
          onCreate
            ? 'Candidates fill in their own details through a link you send them. Add the first one to get started.'
            : 'Candidates fill in their own details through a link a colleague sends them.'
        }
        action={
          onCreate && (
            <Button onClick={onCreate}>
              <Plus className="size-4" />
              Add a candidate
            </Button>
          )
        }
      />
    )
  }
  if (visible.length > 0) return <CandidatesTable candidates={visible} />
  if (searching) return <p className={messageClass}>No candidates match your search.</p>
  return <EmptyState icon={Users} title={filtered ? 'No candidates with this status' : 'No candidates yet'} description="Choose another status, or &quot;All&quot;, to see more candidates." />
}
