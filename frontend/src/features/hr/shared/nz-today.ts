/** Today's calendar date (yyyy-MM-dd) in New Zealand, where the business operates, whatever the browser's zone is. */
export function nzToday(now = new Date()): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Pacific/Auckland' }).format(now)
}
