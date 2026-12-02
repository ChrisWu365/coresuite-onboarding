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
