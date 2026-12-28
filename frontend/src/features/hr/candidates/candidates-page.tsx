import { useQuery } from '@tanstack/react-query'
import { Plus, Users } from 'lucide-react'
import { useMemo, useState } from 'react'
import { candidatesQueryKey } from '@/api/query-keys'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { FocusBar } from '@/components/ui/focus-bar'
import { Input } from '@/components/ui/input'
import { LoadError } from '@/components/ui/load-error'
import { Loading } from '@/components/ui/loading'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { useSearchText } from '@/features/hr/shared/use-search-text'
import { CandidateFormSheet } from './candidate-form-sheet'
import { candidateTabs, filterCandidates, focusName, type CandidateTab, type CandidateView } from './candidate-filter'
import { listCandidates, type Candidate } from './candidates-api'
import { CandidatesTable } from './candidates-table'

const noCandidates: Candidate[] = []
const messageClass = 'p-12 text-center text-sm text-muted-foreground'
const tabLabels: Record<CandidateTab, string> = { 'in-progress': 'In progress', 'needs-you': 'Needs you', waiting: 'Waiting on candidate', finished: 'Finished' }

type Props = Readonly<{
  /** From the URL; empty = the "In progress" tab. */
  view: CandidateView
  onViewChange: (view: CandidateView) => void
}>

export function CandidatesPage({ view, onViewChange }: Props) {
  const search = useSearchText()
  const [creating, setCreating] = useState(false)
  const canManage = useCan('candidates.manage')

  // One unfiltered query: the tab and the search are applied below, so switching never refetches.
  const candidates = useQuery({ queryKey: [...candidatesQueryKey, 'all'], queryFn: () => listCandidates() })
  const all = candidates.data ?? noCandidates
  const { task, status, tab } = view
  const { rows, counts } = useMemo(() => filterCandidates(all, { task, status, tab }, search.text), [all, task, status, tab, search.text])
  const focus = focusName(view)
  const shown = candidates.data ? rows.length : undefined
  const removeFilter = () => onViewChange({})

  const tabs: StatusTab[] = candidateTabs.map((key) => ({
    key,
    label: tabLabels[key],
    count: candidates.data ? counts[key] : undefined,
    // Work that waits for the admin shows its count in the warning tone.
    tone: key === 'needs-you' ? 'warning' : undefined,
  }))

  return (
    <div className="flex flex-col gap-5">
      <PageHeader
        title="Candidates"
        meta={shown !== undefined && <span className="text-heading text-muted-foreground tabular-nums">{shown}</span>}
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
          {focus ? (
            <FocusBar label={focus} count={shown} onRemove={removeFilter} />
          ) : (
            <StatusTabs tabs={tabs} value={tab ?? 'in-progress'} onChange={(key) => onViewChange({ tab: key === 'in-progress' ? undefined : (key as CandidateView['tab']) })} />
          )}
          <Input
            type="search"
            aria-label="Search candidates"
            placeholder="Search name, email or position"
            className="my-2 ml-auto w-64 max-w-full"
            {...search.inputProps}
          />
        </div>

        <CandidatesContent
          loading={candidates.isPending}
          failed={candidates.isError}
          onRetry={() => void candidates.refetch()}
          total={all.length}
          visible={rows}
          onRemoveFilter={focus ? removeFilter : undefined}
          searching={search.text.trim() !== ''}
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
  /** Set while a named filter is on. */
  onRemoveFilter: (() => void) | undefined
  searching: boolean
  onCreate: (() => void) | undefined
}>

function CandidatesContent({ loading, failed, onRetry, total, visible, onRemoveFilter, searching, onCreate }: ContentProps) {
  if (loading) return <Loading>Loading candidates…</Loading>
  if (failed) {
    return <LoadError message="Could not load the candidates. Reload the page to try again." onRetry={onRetry} />
  }
  // A named filter says that nobody is on its list, also in a company without candidates (AC-47.7).
  if (total === 0 && !onRemoveFilter) {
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
  if (searching && total > 0) return <p className={messageClass}>No candidates match your search.</p>
  if (onRemoveFilter) {
    return (
      <EmptyState
        icon={Users}
        title="Nobody is on this list any more."
        action={
          <Button variant="secondary" onClick={onRemoveFilter}>
            Remove filter
          </Button>
        }
      />
    )
  }
  return <EmptyState icon={Users} title="Nobody here." description="Choose another tab to see more candidates." />
}
