import { useQuery } from '@tanstack/react-query'
import { Plus, Users } from 'lucide-react'
import { useMemo, useState } from 'react'
import { candidatesQueryKey } from '@/api/query-keys'
import { HeaderAction } from '@/components/layout/app-shell'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { LoadError } from '@/features/hr/shared/load-error'
import { CandidateFormSheet } from './candidate-form-sheet'
import { statusLabel } from './candidate-status-badge'
import {
  candidateStatuses,
  listCandidates,
  type Candidate,
  type CandidateStatus,
} from './candidates-api'
import { CandidatesTable } from './candidates-table'

const noCandidates: Candidate[] = []
const messageClass = 'p-12 text-center text-sm text-slate-600'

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
      <HeaderAction>
        <Button onClick={() => setCreating(true)}>
          <Plus className="size-4" />
          New candidate
        </Button>
      </HeaderAction>

      <h1 className="text-lg font-semibold">Candidates</h1>

      <section className="rounded-lg border border-slate-200/80 bg-white shadow-xs">
        <div className="flex flex-wrap items-center gap-4 border-b border-slate-200/80 p-3">
          <Input
            type="search"
            aria-label="Search candidates"
            placeholder="Search by name, email or position"
            className="max-w-xs"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
          <StatusFilter value={status} onChange={setStatus} />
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
      </section>

      <CandidateFormSheet open={creating} onClose={() => setCreating(false)} />
    </div>
  )
}

type FilterProps = Readonly<{ value: CandidateStatus | undefined; onChange: (status: CandidateStatus | undefined) => void }>

function StatusFilter({ value, onChange }: FilterProps) {
  const pills: { key: string; label: string; status: CandidateStatus | undefined }[] = [
    { key: 'all', label: 'All', status: undefined },
    ...candidateStatuses.map((s) => ({ key: s, label: statusLabel(s), status: s })),
  ]
  return (
    <div role="group" aria-label="Filter by status" className="ml-auto flex flex-wrap gap-1.5">
      {pills.map((pill) => (
        <Button
          key={pill.key}
          type="button"
          size="sm"
          variant={pill.status === value ? 'default' : 'outline'}
          aria-pressed={pill.status === value}
          onClick={() => onChange(pill.status)}
        >
          {pill.label}
        </Button>
      ))}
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
  onCreate: () => void
}>

function CandidatesContent({ loading, failed, onRetry, total, visible, filtered, onCreate }: ContentProps) {
  if (loading) return <p className={messageClass}>Loading candidates…</p>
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
      <div className="flex flex-col items-center gap-3 p-12 text-center">
        <Users className="size-5 text-slate-400" />
        <p className="text-sm font-medium">{filtered ? 'No candidates with this status' : 'No candidates yet'}</p>
        <p className="max-w-sm text-sm text-slate-600">
          {filtered
            ? 'Choose another status, or "All", to see more candidates.'
            : 'Candidates fill in their own details through a link you send them. Add the first one to get started.'}
        </p>
        {!filtered && (
          <Button onClick={onCreate}>
            <Plus className="size-4" />
            Add a candidate
          </Button>
        )}
      </div>
    )
  }
  if (visible.length === 0) return <p className={messageClass}>No candidates match your search.</p>
  return <CandidatesTable candidates={visible} />
}
