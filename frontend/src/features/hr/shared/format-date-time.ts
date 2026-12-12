// The business operates in New Zealand: timestamps are shown in NZ time whatever the browser's zone is.
const formatter = new Intl.DateTimeFormat('en-NZ', {
  timeZone: 'Pacific/Auckland',
  dateStyle: 'medium',
  timeStyle: 'short',
})

/** Formats an ISO-8601 UTC timestamp from the API in `Pacific/Auckland`. */
export function formatDateTime(iso: string): string {
  return formatter.format(new Date(iso))
}

const dateFormatter = new Intl.DateTimeFormat('en-NZ', { timeZone: 'UTC', dateStyle: 'medium' })

/** Formats a calendar date (`yyyy-MM-dd`) as is: no time zone shift, because it has no time of day. */
export function formatDate(isoDate: string): string {
  return dateFormatter.format(new Date(`${isoDate}T00:00:00Z`))
}

const nzDateFormatter = new Intl.DateTimeFormat('en-NZ', { timeZone: 'Pacific/Auckland', dateStyle: 'medium' })

/** The NZ calendar day of an ISO-8601 UTC timestamp, without the time (list columns). */
export function formatNzDate(iso: string): string {
  return nzDateFormatter.format(new Date(iso))
}
