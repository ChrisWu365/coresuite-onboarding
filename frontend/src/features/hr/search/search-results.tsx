import { Link } from '@tanstack/react-router'
import type { MouseEvent, ReactNode } from 'react'
import { cn } from 'cn'
import { StatusBadge } from '@/features/hr/shared/status-badge'
import { flatOptions, type Badge, type SearchGroup, type SearchOption } from './search-options'

export const optionId = (index: number) => `search-option-${index}`

type Props = Readonly<{
  groups: readonly SearchGroup[]
  old: boolean
  /** The index among all options, in order; -1 when none is active. */
  active: number
  onPoint: (index: number) => void
  onOpen: (option: SearchOption) => void
}>

function Status({ badge }: Readonly<{ badge: Badge }>) {
  if (badge.kind === 'employee') return <StatusBadge kind="employee" status={badge.status} />
  if (badge.kind === 'candidate') return <StatusBadge kind="candidate" status={badge.status} />
  return <StatusBadge kind="activation" status={badge.status} />
}

const plainClick = (event: MouseEvent) => event.button === 0 && !(event.ctrlKey || event.metaKey || event.shiftKey || event.altKey)

const optionClass = 'flex min-h-11 cursor-pointer flex-wrap items-center gap-x-3 gap-y-1 rounded-control px-3 py-1 aria-selected:bg-accent-soft'

/** The listbox of the combobox: named groups, records as real links, links to lists as options without an address. */
export function SearchResults({ groups, old, active, onPoint, onOpen }: Props) {
  const order = flatOptions(groups)
  const common = (option: SearchOption) => {
    const at = order.indexOf(option)
    return { id: optionId(at), role: 'option', 'aria-selected': at === active, onMouseMove: () => onPoint(at) }
  }
  const record = (option: SearchOption): ReactNode => (
    <Link
      key={option.key}
      {...option.target}
      {...common(option)}
      tabIndex={-1}
      className={optionClass}
      onClick={(event) => {
        // Ctrl or middle click is the browser's: a new tab, and the box stays.
        if (!plainClick(event)) return
        event.preventDefault()
        onOpen(option)
      }}
    >
      <span className="min-w-0 flex-1 basis-40">
        <span className="block font-medium break-words text-foreground">{option.name}</span>
        {option.sub && <span className="block text-xs break-words text-muted-foreground">{option.sub}</span>}
      </span>
      {option.badge && <Status badge={option.badge} />}
    </Link>
  )
  const listLink = (option: SearchOption) => (
    <div key={option.key} {...common(option)} className={optionClass} onClick={() => onOpen(option)}>
      <span className="text-[13px] font-medium text-accent">{option.name}</span>
    </div>
  )
  return (
    <div id="search-results" role="listbox" aria-label="Search results" aria-busy={old} className={cn('flex flex-col gap-2', old && 'opacity-50')}>
      {groups.map((group) => (
        <div key={group.title} role="group" aria-label={group.title}>
          <div aria-hidden="true" className="px-3 py-1 text-xs font-semibold text-muted-foreground">
            {group.title}
          </div>
          {group.rows.map((option) => record(option))}
          {group.links.map((option) => listLink(option))}
        </div>
      ))}
    </div>
  )
}
