import { formatDate } from './format-date-time'
import { isIsoDate } from './iso-date'

// Keys without case or spaces, so a field name of the request and its words both match.
const fieldNames: Record<string, string> = {
  fullname: 'preferred name',
  preferredname: 'preferred name',
  email: 'email',
  positiontitle: 'job role',
  jobrole: 'job role',
  payrate: 'pay rate',
  startdate: 'start date',
}
const keyOf = (name: string) => name.replaceAll(' ', '').toLowerCase()

/** AC-46.20: the names of the changed fields, never their values. A detail with no known name is shown as it is. */
export function correctedFields(detail: string): string {
  const names = detail.split(',').map((name) => name.trim())
  if (!names.some((name) => keyOf(name) in fieldNames)) return detail
  return `Changed: ${names.map((name) => fieldNames[keyOf(name)] ?? name).join(', ')}`
}

const lastDayPrefixes = { OffboardingStarted: 'Last day ', OffboardingCancelled: 'Planned last day ', OffboardingDateChanged: '' } as const

/** AC-46.26 / AC-46.28: "yyyy-MM-dd", or "yyyy-MM-dd to yyyy-MM-dd" for a change. Anything else is shown as it is. */
export function lastDayDetail(action: keyof typeof lastDayPrefixes, detail: string): string {
  const days = detail.split(' to ')
  const expected = action === 'OffboardingDateChanged' ? 2 : 1
  if (days.length !== expected || !days.every(isIsoDate)) return detail
  return `${lastDayPrefixes[action]}${days.map(formatDate).join(' to ')}`
}
