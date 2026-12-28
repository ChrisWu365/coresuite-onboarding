import { PanelLeft } from 'lucide-react'
import type { ReactNode } from 'react'
import { cn } from 'cn'
import { Button } from '@/components/ui/button'
import { UserPanel } from './user-panel'

/** How a sidebar is shown: the full column, the icon rail or the phone drawer. */
export type SidebarView = Readonly<{
  /** The 64 px icon rail (desktop only). */
  collapsed?: boolean
  /** Shows the collapse button; omitted in the drawer. */
  onToggle?: () => void
  /** Called when an item is chosen (the drawer closes). */
  onNavigate?: () => void
}>

type Props = SidebarView &
  Readonly<{
    /** Beside the product name; hidden in the rail. */
    chip?: ReactNode
    /** The workspace switcher and what belongs under it. */
    top: ReactNode
    /** The accessible name of the navigation. */
    label: string
    children: ReactNode
  }>

/** The frame of both sidebars (company and console): brand row, switcher, navigation and the account menu at the bottom. */
export function SidebarFrame({ collapsed = false, onToggle, chip, top, label, children }: Props) {
  return (
    <>
      <div className={cn('flex h-[60px] items-center gap-2.5', collapsed ? 'justify-center' : 'pr-3 pl-5')}>
        {!collapsed && (
          <>
            <span aria-hidden="true" className="flex size-7 items-center justify-center rounded-[7px] bg-accent text-[13px] font-bold text-on-accent">
              C
            </span>
            <span className="text-heading text-foreground">CoreSuite</span>
            {chip}
          </>
        )}
        {onToggle && (
          <Button
            variant="ghost"
            size="icon"
            className={cn('text-muted-foreground', !collapsed && 'ml-auto')}
            aria-label={collapsed ? 'Expand menu' : 'Collapse menu'}
            onClick={onToggle}
          >
            <PanelLeft />
          </Button>
        )}
      </div>
      {top}
      <nav aria-label={label} className={cn('flex flex-1 flex-col gap-4 py-2', collapsed ? 'px-2' : 'overflow-y-auto px-3')}>
        {children}
      </nav>
      <UserPanel collapsed={collapsed} />
    </>
  )
}
