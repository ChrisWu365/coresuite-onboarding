import { useQuery } from '@tanstack/react-query'
import { Plus, Users } from 'lucide-react'
import { useMemo, useState } from 'react'
import { candidatesQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { Input } from '@/components/ui/input'
import { LoadError } from '@/components/ui/load-error'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { CandidateFormSheet } from './candidate-form-sheet'
import { statusLabel } from '@/features/hr/shared/status-badge'
import {
  candidateStatuses,
  listCandidates,
  type Candidate,
  type CandidateStatus,
} from './candidates-api'
import { CandidatesTable } from './candidates-table'
import { Loading } from '@/components/ui/loading'

const noCandidates: Candidate[] = []
const messageClass = 'p-12 text-center text-sm text-muted-foreground'

export function CandidatesPage() {
  const [status, setStatus] = useState<CandidateStatus>()
  const [search, setSearch] = useState('')
  const [creating, setCreating] = useState(false)

  const candidates = useQuery({
    queryKey: [...candidatesQueryKey, status ?? 'all'],
    queryFn: () => listCandidates(status),
  })

  const all = candidates.data ?? noCandidates
  const visible = useMemo(() => {
    const term = search.trim().toLowerCase()
    if (!term) return all
    return all.filter((c) => `${c.fullName}\n${c.email}\n${c.positionTitle}`.toLowerCase().includes(term))
  }, [all, search])

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        title="Candidates"
        actions={
          <Button onClick={() => setCreating(true)}>
            <Plus className="size-4" />
            New candidate
          </Button>
        }
      />

      <Card>
        <div className="flex flex-wrap items-center gap-x-4 border-b border-border px-5">
          <StatusFilter value={status} onChange={setStatus} />
          <Input
            type="search"
            aria-label="Search candidates"
            placeholder="Search by name, email or position"
            className="my-2 ml-auto max-w-xs"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
        </div>

        <CandidatesContent
          loading={candidates.isPending}
          failed={candidates.isError}
          onRetry={() => void candidates.refetch()}
          total={all.length}
          visible={visible}
          filtered={status !== undefined}
          onCreate={() => setCreating(true)}
        />
      </Card>

      <CandidateFormSheet open={creating} onClose={() => setCreating(false)} />
    </div>
  )
}

const allKey = 'all'
const tabs: StatusTab[] = [
  { key: allKey, label: 'All' },
  ...candidateStatuses.map((s) => ({ key: s, label: statusLabel('candidate', s) })),
]

type FilterProps = Readonly<{ value: CandidateStatus | undefined; onChange: (status: CandidateStatus | undefined) => void }>

function StatusFilter({ value, onChange }: FilterProps) {
  return <StatusTabs tabs={tabs} value={value ?? allKey} onChange={(key) => onChange(candidateStatuses.find((s) => s === key))} />
}

type ContentProps = Readonly<{
  loading: boolean
  failed: boolean
  onRetry: () => void
  total: number
  visible: Candidate[]
  filtered: boolean
  onCreate: () => void
}>

function CandidatesContent({ loading, failed, onRetry, total, visible, filtered, onCreate }: ContentProps) {
  if (loading) return <Loading>Loading candidates…</Loading>
  if (failed) {
    return (
      <LoadError
        message="Could not load the candidates. Reload the page to try again."
        onRetry={onRetry}
      />
    )
  }
  if (total === 0) {
    return (
      <EmptyState
        icon={Users}
        title={filtered ? 'No candidates with this status' : 'No candidates yet'}
        description={
          filtered
            ? 'Choose another status, or "All", to see more candidates.'
            : 'Candidates fill in their own details through a link you send them. Add the first one to get started.'
        }
        action={
          !filtered && (
            <Button onClick={onCreate}>
              <Plus className="size-4" />
              Add a candidate
            </Button>
          )
        }
      />
    )
  }
  if (visible.length === 0) return <p className={messageClass}>No candidates match your search.</p>
  return <CandidatesTable candidates={visible} />
}
