import { formatNzDate } from '@/features/hr/shared/format-date-time'
import type { DashboardTask, EmailOutboxKind } from './dashboard-api'

// A Record keyed by the generated enum: a kind added to the backend is a type error until it is labelled here.
const emailKindLabels: Record<EmailOutboxKind, string> = { HsLink: 'H&S link', OnboardingComplete: 'Onboarding complete' }

const MINUTE = 60_000
const HOUR = 60 * MINUTE
const DAY = 24 * HOUR

/** "now", "5m", "2h" or "1d": how long ago an event happened. */
export function relativeTime(iso: string, now = Date.now()): string {
  const elapsed = Math.max(0, now - new Date(iso).getTime())
  if (elapsed < MINUTE) return 'now'
  if (elapsed < HOUR) return `${Math.floor(elapsed / MINUTE)}m`
  if (elapsed < DAY) return `${Math.floor(elapsed / HOUR)}h`
  return `${Math.floor(elapsed / DAY)}d`
}

const wholeDaysSince = (iso: string, now: number) => Math.max(0, Math.floor((now - new Date(iso).getTime()) / DAY))

/** "3 days" / "1 day" / "today" style wording around a whole-day age. */
function ago(iso: string, now: number): string {
  const days = wholeDaysSince(iso, now)
  if (days === 0) return 'today'
  return `${days} ${days === 1 ? 'day' : 'days'} ago`
}

/** Up to three names, then "and N more" (the server sends the oldest three and the full count). */
export function namesText(names: readonly string[], count: number): string {
  const more = count - names.length
  return more > 0 ? `${names.join(', ')} and ${more} more` : names.join(', ')
}

/** The wording after the names, by kind: ages come from `since`; `detail` is the email kind or the H&S document. */
export function taskNote(task: DashboardTask, now = Date.now()): string | undefined {
  switch (task.kind) {
    case 'VisaExpired':
    case 'VisaExpiresSoon':
      return undefined // AC-41.7: the expiry date is behind Show on the employee's page
    case 'EmailFailed':
      return task.detail ? emailKindLabels[task.detail as EmailOutboxKind] : undefined
    case 'HsOutstanding':
      return task.detail ?? undefined
  }
  if (!task.since) return undefined
  switch (task.kind) {
    case 'HsMissing': // since the employee was created in CoreSuite
    case 'RightToWorkMissing':
    case 'LastDayPassed':
      return `since ${formatNzDate(task.since)}`
    case 'LinkExpired':
      return `expired ${ago(task.since, now)}`
    case 'ToReview': {
      const days = wholeDaysSince(task.since, now)
      return days === 0 ? 'oldest today' : `oldest ${days} ${days === 1 ? 'day' : 'days'}`
    }
    case 'ContractsAwaitingSignature':
      return `sent ${ago(task.since, now)}`
    default:
      return undefined
  }
}

const dayMonth = new Intl.DateTimeFormat('en-NZ', { timeZone: 'UTC', day: 'numeric', month: 'short' })
const dayOnly = new Intl.DateTimeFormat('en-NZ', { timeZone: 'UTC', day: 'numeric' })
const monthOnly = new Intl.DateTimeFormat('en-NZ', { timeZone: 'UTC', month: 'short' })
const at = (date: string) => new Date(`${date}T00:00:00Z`)

/** A calendar date without the year: "19 Dec". */
export const shortDay = (date: string) => dayMonth.format(at(date))

/** "Start 15 Dec", "Start 15–16 Dec" or "Start 28 Dec – 3 Jan". */
export function startRange(first: string, last: string | null): string {
  if (!last || last === first) return `Start ${shortDay(first)}`
  if (monthOnly.format(at(first)) === monthOnly.format(at(last))) return `Start ${dayOnly.format(at(first))}–${shortDay(last)}`
  return `Start ${shortDay(first)} – ${shortDay(last)}`
}
