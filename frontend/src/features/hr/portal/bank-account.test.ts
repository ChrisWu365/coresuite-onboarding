import { describe, expect, it } from 'vitest'
import { normalizeBankAccount } from './bank-account'

describe('normalizeBankAccount (AC-10.14)', () => {
  it.each([
    ['12-3456-7890123-00', '12-3456-7890123-000'],
    ['12-3456-7890123-01', '12-3456-7890123-001'],
    ['12-3456-7890123-123', '12-3456-7890123-123'],
    ['12 3456 7890123 00', '12-3456-7890123-000'],
    ['  12-3456-7890123-00  ', '12-3456-7890123-000'],
    ['123456789012300', '12-3456-7890123-000'],
    ['1234567890123123', '12-3456-7890123-123'],
  ])('normalises %s to %s (suffix padded to three digits)', (input, expected) => {
    expect(normalizeBankAccount(input)).toBe(expected)
  })

  it.each([
    '',
    '12-3456-7890123',
    '12-3456-7890123-0',
    '12-3456-7890123-0000',
    '1-3456-7890123-00',
    '12-345-7890123-00',
    '12-3456-789012-00',
    '12-3456-7890123-00-1',
    '12-3456-78901x3-00',
    '12345678901230',
  ])('rejects %j', (input) => {
    expect(normalizeBankAccount(input)).toBeUndefined()
  })
})
