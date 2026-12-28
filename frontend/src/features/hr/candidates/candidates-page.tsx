import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Plus, Users } from 'lucide-react'
import { useState } from 'react'
import { PageHeader } from '@/components/layout/page-header'
import { useCan } from '@/components/layout/use-can'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import { FocusBar } from '@/components/ui/focus-bar'
import { StatusTabs, type StatusTab } from '@/components/ui/status-tabs'
import { asked } from '@/features/hr/shared/list-counts'
import { ListToolbar } from '@/features/hr/shared/list-toolbar'
import { PagedList } from '@/features/hr/shared/paged-list'
import { useSearchText } from '@/features/hr/shared/use-search-text'
import { CandidateFormSheet } from './candidate-form-sheet'
import { candidateTabs, focusName, tabApi, viewQuery, type CandidateTab, type CandidateView } from './candidate-filter'
import { candidateListKey, listCandidates, type CandidateSort } from './candidates-api'
import { CandidatesTable } from './candidates-table'

const tabLabels: Record<CandidateTab, string> = { 'in-progress': 'In progress', 'needs-you': 'Needs you', waiting: 'Waiting on candidate', finished: 'Finished' }
const sortOptions = [
  ['', 'Newest first'],
  ['Oldest', 'Oldest first'],
  ['Name', 'Name'],
] as const

type Props = Readonly<{
  /** From the URL; empty = the "In progress" tab. */
  view: CandidateView
  onViewChange: (view: CandidateView) => void
  /** undefined = newest first. */
  sort: Exclude<CandidateSort, 'Newest'> | undefined
  onSortChange: (sort: Exclude<CandidateSort, 'Newest'> | undefined) => void
  page: number
  onPageChange: (page: number) => void
}>

export function CandidatesPage({ view, onViewChange, sort, onSortChange, page, onPageChange }: Props) {
  const search = useSearchText()
  const term = search.committed.trim()
  const [creating, setCreating] = useState(false)
  const canManage = useCan('candidates.manage')

  const query = { ...viewQuery(view), search: term || undefined, sort, page: page > 1 ? page : undefined }
  const filter = viewQuery(view)
  const countsFor = JSON.stringify([term, filter.linkExpired ?? false])
  const totalFor = JSON.stringify([term, filter])
  const candidates = useQuery({
    queryKey: candidateListKey(query),
    queryFn: () => asked(listCandidates(query), { countsFor, totalFor }),
    placeholderData: keepPreviousData,
  })
  const { data } = candidates
  const stale = data?.countsFor !== countsFor
  const focus = focusName(view)
  const tab = view.tab ?? 'in-progress'
  // The selected tab's count; under a named filter, everything it lists.
  let shown: number | undefined
  if (focus) shown = data?.totalFor === totalFor ? Number(data.totalCount) : undefined
  else if (data && !stale) shown = Number(data.counts[tabApi[tab].count])
  const removeFilter = () => onViewChange({})

  const tabs: StatusTab[] = candidateTabs.map((key) => ({
    key,
    label: tabLabels[key],
    count: data && Number(data.counts[tabApi[key].count]),
    stale,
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
            <StatusTabs tabs={tabs} value={tab} onChange={(key) => onViewChange({ tab: key === 'in-progress' ? undefined : (key as CandidateView['tab']) })} />
          )}
          <ListToolbar searchLabel="Search candidates" inputProps={search.inputProps} sort={sort} sortOptions={sortOptions} onSortChange={onSortChange} />
        </div>

        <PagedList
          noun="candidates"
          icon={Users}
          query={candidates}
          typing={search.text.trim() !== term}
          onPageChange={onPageChange}
          searching={term !== ''}
          onRemoveFilter={focus ? removeFilter : undefined}
          empty={
            <NoCandidates
              // Every candidate is either in progress or finished.
              none={Number(candidates.data?.counts.inProgress) + Number(candidates.data?.counts.finished) === 0}
              onCreate={canManage ? () => setCreating(true) : undefined}
            />
          }
        >
          {(items) => <CandidatesTable candidates={items} />}
        </PagedList>
      </Card>

      <CandidateFormSheet open={creating} onClose={() => setCreating(false)} />
    </div>
  )
}

/** Nothing to list and no search or named filter: an empty company, or an empty tab. */
function NoCandidates({ none, onCreate }: Readonly<{ none: boolean; onCreate: (() => void) | undefined }>) {
  if (!none) return <EmptyState icon={Users} title="Nobody here." description="Choose another tab to see more candidates." />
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
