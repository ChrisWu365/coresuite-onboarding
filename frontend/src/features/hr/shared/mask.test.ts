import { describe, expect, it } from 'vitest'
import { maskAddress, maskDate, maskDigits, maskIp, maskUserAgent } from './mask'

describe('mask helpers', () => {
  it.each([
    ['49-091-850', 3, '••-•••-850'],
    ['049091850', 3, '••••••850'],
    ['12-3456-7890123-00', 4, '••-••••-•••••23-00'],
    ['12', 4, '••'],
    ['1234', 4, '••••'],
    ['', 4, ''],
  ])('AC-28.2 maskDigits(%s, %i) = %s, AC-28.4 never in full when too short', (value, keep, expected) => {
    expect(maskDigits(value, keep)).toBe(expected)
  })

  it.each([
    ['1990-04-02', '•• ••• 1990'],
    ['2027-03-01T00:00:00Z', '•• ••• 2027'],
    ['not a date', '•• ••• ••••'],
  ])('AC-28.2 maskDate(%s) keeps only the year', (iso, expected) => {
    expect(maskDate(iso)).toBe(expected)
  })

  it.each([
    ['1 Queen Street, Auckland', '•••, Auckland'],
    ['Flat 2, 1 Queen Street, Auckland 1010', '•••, Auckland 1010'],
    ['1 Queen Street', '•••'],
    ['1 Queen Street,', '•••'],
  ])('AC-28.2 maskAddress(%s) keeps the part after the last comma', (address, expected) => {
    expect(maskAddress(address)).toBe(expected)
  })

  it.each([
    ['203.0.113.7', '203.0.•••.•••'],
    ['2001:db8::1', '2001:•••'],
    ['::1', '•••'],
    ['unknown', '•••'],
  ])('AC-28.2 maskIp(%s) = %s', (ip, expected) => {
    expect(maskIp(ip)).toBe(expected)
  })

  it.each([
    ['Mozilla/5.0 (Windows NT 10.0) Chrome/120', 'Mozilla/5.0 •••'],
    ['TestBrowser/1.0', 'TestBrowser/1.0 •••'],
    ['  ', '•••'],
  ])('AC-28.2 maskUserAgent(%s) keeps the first word', (agent, expected) => {
    expect(maskUserAgent(agent)).toBe(expected)
  })
})
