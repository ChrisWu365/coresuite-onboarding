import type { ReactNode } from 'react'
import { PastDueBanner } from './past-due-banner'
import { ShellFrame } from './shell-frame'
import { Sidebar, type NavCounts } from './sidebar'

/** The company workspace's layout: the shared shell with the company sidebar and, above every page, the past-due warning. */
export function AppShell({ children, navCounts }: Readonly<{ children: ReactNode; navCounts?: NavCounts }>) {
  return (
    <ShellFrame sidebar={(view) => <Sidebar {...view} counts={navCounts} />}>
      <PastDueBanner />
      {children}
    </ShellFrame>
  )
}
