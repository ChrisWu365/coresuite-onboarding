import { describe, expect, it } from 'vitest'
import { dateOfBirthProblem } from './date-of-birth'

const today = new Date(Date.UTC(2026, 11, 3))

describe('dateOfBirthProblem', () => {
  it.each([
    ['1990-04-02', undefined],
    ['2026-12-02', undefined],
    ['2026-12-03', 'Date of birth must be in the past.'],
    ['2030-01-01', 'Date of birth must be in the past.'],
    ['1906-12-03', undefined],
    ['1906-12-02', 'Date of birth must be within the last 120 years.'],
    ['not-a-date', 'Enter a valid date.'],
    ['2026-13-40', 'Enter a valid date.'],
  ])('%s -> %s', (value, expected) => {
    expect(dateOfBirthProblem(value, today)).toBe(expected)
  })
})
