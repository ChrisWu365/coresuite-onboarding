import { Lock } from 'lucide-react'
import type { components } from '@/api/schema'

export type WithheldGroup = components['schemas']['WithheldGroup']

/** AC-31.11: whether the server withheld a group from this record. Decided from `withheld`, never from a null value, so "not provided" and "no access" stay apart. */
export const isWithheld = (withheld: readonly WithheldGroup[] | undefined, group: WithheldGroup): boolean => withheld?.includes(group) ?? false

/** AC-31.13: what a withheld group shows in place of its values, with no Show button. */
export function NoAccess({ label, hint }: Readonly<{ label?: string; hint?: string }>) {
  const note = (
    <p className="flex items-center gap-2 text-[13px] text-muted-foreground">
      <Lock aria-hidden className="size-4" />
      You do not have access to these details
    </p>
  )
  if (!label) return note
  return (
    <div className="flex flex-col gap-1 rounded-control border border-border bg-subtle p-3">
      <span className="text-[13px] font-medium text-foreground">{label}</span>
      {note}
      {hint && <span className="text-xs text-muted-foreground">{hint}</span>}
    </div>
  )
}
