import { describe, expect, it } from 'vitest'
import { dateOfBirthProblem, portalSchema } from './portal-schema'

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

describe('portalSchema', () => {
  const valid = {
    dateOfBirth: '1990-04-02',
    phone: '1',
    address: 'a',
    emergencyContactName: 'n',
    emergencyContactPhone: 'p',
    emergencyContactRelationship: 'r',
  }

  it('accepts a complete submission and trims values', () => {
    expect(portalSchema.parse({ ...valid, phone: '  021  ' }).phone).toBe('021')
  })

  it.each([
    ['phone', 51],
    ['address', 501],
    ['emergencyContactName', 201],
    ['emergencyContactPhone', 51],
    ['emergencyContactRelationship', 101],
  ])('rejects %s over its limit and a blank value', (field, length) => {
    expect(portalSchema.safeParse({ ...valid, [field]: 'x'.repeat(length) }).success).toBe(false)
    expect(portalSchema.safeParse({ ...valid, [field]: '   ' }).success).toBe(false)
    expect(portalSchema.safeParse({ ...valid, [field]: 'x'.repeat(length - 1) }).success).toBe(true)
  })
})
