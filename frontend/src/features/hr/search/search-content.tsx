import { Search } from 'lucide-react'
import { Dialog } from 'radix-ui'
import { useEffect, useRef, useState, type KeyboardEvent } from 'react'
import { cn } from 'cn'
import { useSiteLimited } from '@/components/layout/use-can'
import { useTenants } from '@/components/layout/tenant-context'
import { Button } from '@/components/ui/button'
import { searchesPeople, searchLabel, useSearchAreas } from './search-areas'
import { SearchLines, type SearchState } from './search-lines'
import { flatOptions, resultsAnnouncement, searchGroups, type SearchOption } from './search-options'
import { optionId, SearchResults } from './search-results'
import { useGlobalSearch } from './use-global-search'

type Props = Readonly<{ changed: boolean; onOpen: (option: SearchOption) => void }>

function stateOf(search: ReturnType<typeof useGlobalSearch>, options: number, changed: boolean): SearchState {
  if (changed && search.typed === '') return 'changed'
  if (!search.long) return 'start'
  if (search.failed) return 'failed'
  if (search.slow) return 'slow'
  if (options > 0) return 'results'
  return search.answer && !search.pending ? 'none' : 'searching'
}

const announcements: Partial<Record<SearchState, string>> = {
  changed: 'Your access has changed',
  slow: 'Still searching…',
  none: 'No matches',
}

/** Everything in the box that an access change must forget: it is mounted again under the new version. */
export function SearchContent({ changed, onOpen }: Props) {
  const search = useGlobalSearch()
  const areas = useSearchAreas()
  const limited = useSiteLimited()
  const siteCount = useTenants()?.active.siteCount
  const field = useRef<HTMLInputElement>(null)
  const [cursor, setCursor] = useState<{ of: unknown; index: number }>({ of: undefined, index: 0 })

  useEffect(() => field.current?.focus(), [])

  const groups = search.answer && !search.failed ? searchGroups(search.answer.found, search.answer.text) : []
  const options = flatOptions(groups)
  const index = cursor.of === search.answer && cursor.index < options.length ? cursor.index : 0
  const active = search.pending || options.length === 0 ? -1 : index
  const state = stateOf(search, options.length, changed)
  const atSites = limited && areas.some((area) => area.key === 'employees' || area.key === 'sites')
  const label = searchLabel(areas)
  const settled = state === 'results' && !search.pending && search.answer
  const announcement = settled ? resultsAnnouncement(settled.found, groups) : (announcements[state] ?? '')

  useEffect(() => {
    if (active >= 0) document.getElementById(optionId(active))?.scrollIntoView?.({ block: 'nearest' })
  }, [active])

  const point = (to: number) => setCursor({ of: search.answer, index: to })

  function onKeyDown(event: KeyboardEvent) {
    // Keys of an input method belong to the composition.
    if (event.nativeEvent.isComposing || event.keyCode === 229) return
    if (event.key === 'Enter') {
      event.preventDefault()
      const chosen = options[active]
      if (chosen) onOpen(chosen)
      else search.sendNow()
    } else if ((event.key === 'ArrowDown' || event.key === 'ArrowUp') && active >= 0) {
      event.preventDefault()
      const step = event.key === 'ArrowDown' ? 1 : options.length - 1
      point((active + step) % options.length)
    }
  }

  return (
    <>
      <div className="flex items-center gap-2 border-b border-border py-2 pr-2 pl-4">
        <Search aria-hidden="true" className="size-4 shrink-0 text-muted-foreground" />
        <input
          ref={field}
          type="text"
          role="combobox"
          aria-expanded={options.length > 0}
          aria-controls={options.length > 0 ? 'search-results' : undefined}
          aria-activedescendant={active >= 0 ? optionId(active) : undefined}
          aria-autocomplete="list"
          aria-label={label}
          placeholder={label}
          maxLength={254}
          autoComplete="off"
          spellCheck={false}
          value={search.typed}
          onChange={(event) => search.type(event.target.value)}
          onKeyDown={onKeyDown}
          className="h-10 min-w-0 flex-1 bg-transparent text-base text-foreground outline-none"
        />
        <Dialog.Close asChild>
          <Button type="button" variant="ghost" size="sm">
            Close
          </Button>
        </Dialog.Close>
      </div>
      <p role="status" className="sr-only">
        {announcement}
      </p>
      <div className="min-h-0 overflow-y-auto p-2">
        <SearchLines
          state={state}
          areas={areas.map((area) => area.title).join(', ')}
          people={searchesPeople(areas)}
          noSites={atSites && Number(siteCount) === 0}
          onRetry={() => {
            search.retry()
            field.current?.focus()
          }}
        />
        {options.length > 0 && <SearchResults groups={groups} old={search.pending} active={active} onPoint={point} onOpen={onOpen} />}
      </div>
      {/* The keys mean nothing on a phone. */}
      <div className={cn('flex-wrap gap-x-4 gap-y-1 border-t border-border px-4 py-2 text-xs text-muted-foreground', atSites ? 'flex' : 'hidden sm:flex')}>
        {atSites && <span>You see the people at your sites.</span>}
        <span className="hidden sm:inline">↑ ↓ to move · Enter to open · Esc to close</span>
      </div>
    </>
  )
}
