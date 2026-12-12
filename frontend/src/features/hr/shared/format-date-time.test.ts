import { expect, it } from 'vitest'
import { formatDate, formatDateTime, formatNzDate } from './format-date-time'

// Whitespace differs between ICU versions (plain or narrow no-break space before am/pm).
const normalise = (text: string) => text.replace(/\s/g, ' ')

it('shows a UTC timestamp in New Zealand daylight time (UTC+13)', () => {
  expect(normalise(formatDateTime('2026-12-02T23:30:00Z'))).toBe('3 Dec 2026, 12:30 pm')
})

it('shows a UTC timestamp in New Zealand standard time (UTC+12)', () => {
  expect(normalise(formatDateTime('2026-06-30T13:05:00Z'))).toBe('1 Jul 2026, 1:05 am')
})

it('shows a calendar date as written, whatever the browser zone is', () => {
  expect(formatDate('2026-12-03')).toBe('3 Dec 2026')
  expect(formatDate('2026-01-01')).toBe('1 Jan 2026')
})

it('AC-22.13 shows the New Zealand day of a timestamp, not the UTC day', () => {
  expect(formatNzDate('2026-12-02T23:30:00Z')).toBe('3 Dec 2026')
})
