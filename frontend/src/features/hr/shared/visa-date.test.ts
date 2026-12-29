import { describe, expect, it } from 'vitest'
import { isTooFarAhead, isTooFarBack, isVisaStatus, shiftYears } from './visa-date'

describe('visa date range', () => {
  it('AC-56.4 allows exactly 10 years either side and refuses the next day', () => {
    expect(isTooFarAhead('2036-12-29', '2026-12-29')).toBe(false)
    expect(isTooFarAhead('2036-12-30', '2026-12-29')).toBe(true)
    expect(isTooFarBack('2016-12-29', '2026-12-29')).toBe(false)
    expect(isTooFarBack('2016-12-28', '2026-12-29')).toBe(true)
  })

  it('AC-56.4 ends on 28 February when today is a leap day and the other year has none', () => {
    expect(shiftYears('2028-02-29', 10)).toBe('2038-02-28')
    expect(shiftYears('2028-02-29', -10)).toBe('2018-02-28')
    expect(shiftYears('2028-02-29', 4)).toBe('2032-02-29')
  })

  it('AC-56.3 only a work or student visa has a date', () => {
    expect(['WorkVisa', 'StudentVisa', 'NzCitizen', ''].map((status) => isVisaStatus(status))).toEqual([true, true, false, false])
  })
})
