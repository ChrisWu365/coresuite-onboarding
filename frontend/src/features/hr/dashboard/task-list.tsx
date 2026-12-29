import { ChevronRight, CircleCheck } from 'lucide-react'
import { cn } from 'cn'
import { Badge } from '@/components/ui/badge'
import { Card, CardHeader } from '@/components/ui/card'
import { EmptyState } from '@/components/ui/empty-state'
import type { DashboardTask, DashboardTaskKind } from './dashboard-api'
import { namesText, taskNote } from './dashboard-format'
import { TaskLink } from './task-link'

const titles: Record<DashboardTaskKind, string> = {
  LinkExpired: 'Onboarding link expired',
  ToReview: 'Candidates to review',
  ReadyToActivate: 'Ready to activate',
  VisaExpired: 'Visa expired',
  // 90 days is `WorkRights.ExpiryWarningDays` on the server.
  VisaExpiresSoon: 'Visa expires within 90 days',
  RightToWorkMissing: 'Right to work not recorded',
  EmailFailed: 'Email failed to send',
  ContractsAwaitingSignature: 'Contracts awaiting signature',
  HsOutstanding: 'H&S acknowledgements outstanding',
  HsMissing: 'Workers missing a mandatory H&S document',
  LastDayPassed: 'Last day has passed',
}

const rowClass = 'flex items-center gap-3 px-5 py-3 [a&]:hover:bg-subtle'

/** One of the two dashboard lists: items in the order the server sent (overdue first), "N open" in the header. */
export function TaskList({ title, tasks }: Readonly<{ title: string; tasks: readonly DashboardTask[] }>) {
  const open = tasks.reduce((sum, task) => sum + Number(task.count), 0)
  return (
    <Card aria-label={title}>
      <CardHeader title={title} actions={open > 0 && <Badge tone="warning">{open} open</Badge>} />
      {tasks.length === 0 ? (
        <EmptyState icon={CircleCheck} title="Nothing to do here" />
      ) : (
        <ul className="divide-y divide-border">
          {tasks.map((task) => (
            <li key={task.kind}>
              <TaskItem task={task} />
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}

function TaskItem({ task }: Readonly<{ task: DashboardTask }>) {
  const note = taskNote(task)
  const detail = [namesText(task.names, Number(task.count)), note].filter(Boolean).join(' · ')
  return (
    <TaskLink task={task} className={rowClass}>
      <span
        data-slot="task-count"
        className={cn(
          'flex size-8 flex-none items-center justify-center rounded-lg border text-sm font-bold tabular-nums',
          task.overdue ? 'border-danger-border bg-danger-soft text-danger' : 'border-warning-border bg-warning-soft text-warning',
        )}
      >
        {Number(task.count)}
      </span>
      <span className="flex min-w-0 flex-1 flex-col">
        <span className="font-semibold text-foreground">{titles[task.kind]}</span>
        {detail && <span className="truncate text-[13px] text-muted-foreground">{detail}</span>}
      </span>
      {task.overdue && <Badge tone="danger">Overdue</Badge>}
      <ChevronRight aria-hidden="true" className="size-4 flex-none text-muted-foreground" />
    </TaskLink>
  )
}
