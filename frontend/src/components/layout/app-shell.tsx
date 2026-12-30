import type { ReactNode } from 'react'
import { PastDueBanner } from './past-due-banner'
import type { SearchSlot } from './search-slot'
import { ShellFrame } from './shell-frame'
import { Sidebar, type NavCounts } from './sidebar'

/** The company workspace's layout: the shared shell with the company sidebar and, above every page, the past-due warning. */
export function AppShell({ children, navCounts, search }: Readonly<{ children: ReactNode; navCounts?: NavCounts; search?: SearchSlot }>) {
  return (
    // The drawer (the view with `onNavigate`) has no search button: the phone bar beside it does.
    <ShellFrame search={search} sidebar={(view) => <Sidebar {...view} counts={navCounts} search={view.onNavigate ? undefined : search} />}>
      <PastDueBanner />
      {children}
    </ShellFrame>
  )
}
