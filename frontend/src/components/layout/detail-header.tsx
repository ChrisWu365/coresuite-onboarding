import { usePageTitle } from './use-page-title'
import type { LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { Avatar } from '@/components/ui/avatar'
import { Card } from '@/components/ui/card'
import { Breadcrumb } from './page-header'

type Props = Readonly<{
  breadcrumb: readonly ReactNode[]
  /** The person's name: the page's `h1` and the avatar's initials. */
  name: string
  /** Status badges beside the name. */
  badges?: ReactNode
  /** One line under the name. */
  subline?: ReactNode
  /** The page's actions, on the right. */
  actions?: ReactNode
  /** A row of `Fact`s under a divider. */
  facts?: ReactNode
  /** Anything else inside the card (the candidate's progress bar). */
  children?: ReactNode
}>

/** The header card of a person's detail page: breadcrumb above, then avatar, name, badges, subline, actions, facts. */
export function DetailHeader({ breadcrumb, name, badges, subline, actions, facts, children }: Props) {
  usePageTitle(name)
  return (
    <>
      <Breadcrumb items={breadcrumb} />
      <Card className="flex flex-col gap-4 p-5">
        <div className="flex flex-wrap items-center gap-4">
          <Avatar name={name} size="lg" />
          <div className="flex min-w-0 flex-[1_1_280px] flex-col gap-1">
            <div className="flex flex-wrap items-center gap-2.5">
              <h1 className="text-title tracking-[-0.01em] text-foreground">{name}</h1>
              {badges}
            </div>
            {subline && <div className="text-body">{subline}</div>}
          </div>
          {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
        </div>
        {facts && <div className="flex flex-wrap gap-x-8 gap-y-3 border-t border-divider pt-4">{facts}</div>}
        {children}
      </Card>
    </>
  )
}

/** An icon and a value in the header's facts row; the label is for screen readers. */
export function Fact({ icon: Icon, label, children }: Readonly<{ icon: LucideIcon; label: string; children: ReactNode }>) {
  return (
    <div className="flex min-w-0 items-center gap-2">
      <Icon aria-hidden="true" className="size-4 flex-none text-muted-foreground" />
      <span className="sr-only">{label}</span>
      <span className="font-medium break-words">{children}</span>
    </div>
  )
}
