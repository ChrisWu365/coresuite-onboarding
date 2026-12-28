import { describe, expect, it } from 'vitest'
import { correctedFields, lastDayDetail } from './correction-details'

describe('AC-46.20 AC-46.26 AC-46.28 history details of corrections', () => {
  it('names the corrected fields in words and keeps an unknown one as it is', () => {
    expect(correctedFields('fullName, email, positionTitle, payRate, startDate')).toBe('Changed: preferred name, email, job role, pay rate, start date')
    expect(correctedFields('Email,mystery')).toBe('Changed: email, mystery')
    expect(correctedFields('something else entirely')).toBe('something else entirely')
  })

  it('formats the planned day and the old and new day', () => {
    expect(lastDayDetail('OffboardingCancelled', '2026-12-23')).toBe('Planned last day 23 Dec 2026')
    expect(lastDayDetail('OffboardingStarted', '2026-12-23')).toBe('Last day 23 Dec 2026')
    expect(lastDayDetail('OffboardingDateChanged', '2026-12-23 to 2027-01-15')).toBe('23 Dec 2026 to 15 Jan 2027')
  })

  it('shows a detail it cannot parse as it is', () => {
    expect(lastDayDetail('OffboardingCancelled', 'soon')).toBe('soon')
    expect(lastDayDetail('OffboardingStarted', 'soon')).toBe('soon')
    expect(lastDayDetail('OffboardingDateChanged', '2026-02-30 to later')).toBe('2026-02-30 to later')
  })
})
