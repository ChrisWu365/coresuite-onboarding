import { expect, it } from 'vitest'
import { formatDateTime } from './format-date-time'

// Whitespace differs between ICU versions (plain or narrow no-break space before am/pm).
const normalise = (text: string) => text.replace(/\s/g, ' ')

it('shows a UTC timestamp in New Zealand daylight time (UTC+13)', () => {
  expect(normalise(formatDateTime('2026-12-02T23:30:00Z'))).toBe('3 Dec 2026, 12:30 pm')
})

it('shows a UTC timestamp in New Zealand standard time (UTC+12)', () => {
  expect(normalise(formatDateTime('2026-06-30T13:05:00Z'))).toBe('1 Jul 2026, 1:05 am')
})
