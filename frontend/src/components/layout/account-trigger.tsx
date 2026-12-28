import { ChevronsUpDown, CircleUser } from 'lucide-react'
import type { ComponentProps } from 'react'
import { cn } from 'cn'
import { RailTip } from './rail-tip'

export type AccountTriggerProps = Readonly<{
  /** Absent while `me` is loading or could not be loaded: the button still opens the menu, so sign-out stays reachable. */
  email: string | undefined
  role: string | undefined
  collapsed: boolean
}>

/** The signed-in user at the bottom of the sidebar, and the button of the account menu. */
export function AccountTrigger({ email, role, collapsed, className, ...props }: AccountTriggerProps & ComponentProps<'button'>) {
  return (
    <button
      type="button"
      aria-label={email ? `Account: ${email}` : 'Account'}
      className={cn(
        'group relative flex min-h-11 items-center gap-2.5 rounded-control p-1 text-left text-foreground hover:bg-hover',
        collapsed ? 'size-11 justify-center' : 'w-full',
        className,
      )}
      {...props}
    >
      <span aria-hidden="true" className="flex size-8 flex-none items-center justify-center rounded-full bg-accent-soft text-xs font-semibold text-accent">
        {email ? email.slice(0, 2).toUpperCase() : <CircleUser className="size-4" />}
      </span>
      {!collapsed && (
        <>
          <span className="min-w-0 flex-1">
            <span className="block truncate text-[13px] font-semibold" title={email}>
              {email ?? 'Account'}
            </span>
            {email && <span className="block truncate text-xs text-muted-foreground">{role}</span>}
          </span>
          <ChevronsUpDown aria-hidden="true" className="size-3.5 text-muted-foreground" />
        </>
      )}
      {collapsed && <RailTip label="Account" />}
    </button>
  )
}
