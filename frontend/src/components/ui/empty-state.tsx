import * as React from "react"
import { Inbox, type LucideIcon } from "lucide-react"

type Props = Readonly<{
  title: string
  description?: string
  action?: React.ReactNode
  icon?: LucideIcon
}>

/** A list or section with nothing to show: icon, title, one sentence and an optional action. */
export function EmptyState({ title, description, action, icon: Icon = Inbox }: Props) {
  return (
    <div data-slot="empty-state" className="flex flex-col items-center gap-2 px-6 py-8 text-center">
      <span className="flex size-10 items-center justify-center rounded-full bg-neutral-soft text-muted-foreground">
        <Icon aria-hidden="true" className="size-5" />
      </span>
      <p className="font-semibold text-foreground">{title}</p>
      {description && <p className="max-w-sm text-[13px] text-muted-foreground">{description}</p>}
      {action}
    </div>
  )
}
