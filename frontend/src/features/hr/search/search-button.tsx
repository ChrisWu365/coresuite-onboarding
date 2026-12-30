import { Search } from 'lucide-react'
import { RailTip } from '@/components/layout/rail-tip'
import type { SearchSlotView } from '@/components/layout/search-slot'
import { Button } from '@/components/ui/button'

type Props = Readonly<{ view: SearchSlotView; onOpen: (from: HTMLElement) => void }>

/** AC-59.15: the button that opens the box, in the full sidebar, the icon rail and the phone bar. */
export function SearchButton({ view, onOpen }: Props) {
  const common = { type: 'button', 'aria-keyshortcuts': 'Control+/', onClick: (event: { currentTarget: HTMLElement }) => onOpen(event.currentTarget) } as const
  if (view === 'bar') {
    return (
      <Button {...common} variant="ghost" size="icon" aria-label="Search">
        <Search />
      </Button>
    )
  }
  if (view === 'rail') {
    return (
      <div className="flex justify-center px-2 pb-1">
        <Button {...common} variant="ghost" size="icon" aria-label="Search" className="group relative text-muted-foreground">
          <Search />
          <RailTip label="Search" />
        </Button>
      </div>
    )
  }
  return (
    <div className="px-3 pb-2">
      <button {...common} className="flex h-9 w-full cursor-pointer items-center gap-2.5 rounded-control border border-border bg-surface px-2.5 text-sm text-muted-foreground hover:bg-hover">
        <Search aria-hidden="true" className="size-4 shrink-0" />
        <span>Search</span>
        <span aria-hidden="true" className="ml-auto rounded border border-border px-1.5 text-[11px]">
          Ctrl /
        </span>
      </button>
    </div>
  )
}
