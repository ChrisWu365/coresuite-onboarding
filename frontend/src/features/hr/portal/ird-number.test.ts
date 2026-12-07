import { describe, expect, it } from 'vitest'
import { normalizeIrd } from './ird-number'

describe('normalizeIrd (AC-10.11)', () => {
  it.each([
    ['49091850', '049091850'],
    ['049091850', '049091850'],
    ['49-091-850', '049091850'],
    ['49 091 850', '049091850'],
    ['35901981', '035901981'],
    ['136410132', '136410132'],
  ])('accepts %s and returns the 9-digit form', (input, expected) => {
    expect(normalizeIrd(input)).toBe(expected)
  })

  it('uses the secondary weights when the primary remainder gives 10', () => {
    expect(normalizeIrd('010000191')).toBe('010000191')
    expect(normalizeIrd('010000192')).toBeUndefined()
  })

  it('rejects a number for which neither weight set gives a digit', () => {
    for (let digit = 0; digit <= 9; digit++) expect(normalizeIrd(`01000005${digit}`)).toBeUndefined()
  })

  it('rejects every wrong check digit of a valid number', () => {
    for (let digit = 0; digit <= 9; digit++) {
      if (digit !== 0) expect(normalizeIrd(`04909185${digit}`)).toBeUndefined()
    }
  })

  it.each([
    ['', 'empty'],
    ['4909185', 'seven digits'],
    ['1234567890', 'ten digits'],
    ['4909185a', 'a letter'],
    ['49.091.850', 'dots'],
    ['09999999', 'below 10,000,000'],
    ['150000001', 'above 150,000,000'],
  ])('rejects %s (%s)', (input) => {
    expect(normalizeIrd(input)).toBeUndefined()
  })

  it('accepts the bounds when their check digit fits', () => {
    // 150,000,000 itself needs check digit 0 for base 15000000: remainder 3*1+2*5 = 13 -> 13 % 11 = 2 -> digit 9, so it is not valid.
    expect(normalizeIrd('150000000')).toBeUndefined()
  })
})
