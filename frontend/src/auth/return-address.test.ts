import { afterEach, describe, expect, it } from 'vitest'
import { currentAddress, safeReturnAddress } from './return-address'

afterEach(() => window.history.replaceState(null, '', '/'))

describe('the address the sign-in returns to', () => {
  it.each([
    '/app',
    '/app/',
    '/app/employees/e-1',
    '/app/candidates?status=PendingReview',
    '/app/employees?status=Active&site=none#history',
    '/app?company=3b9f6a52-0000-4000-8000-0000000000a1',
    '/platform',
    '/platform/t-kauri?created=true',
    '/APP/Candidates',
    '/Platform',
  ])('AC-45.16 keeps %s', (value) => {
    expect(safeReturnAddress(value)).toBe(value)
  })

  it.each<unknown>([
    'https://evil.test',
    'https://evil.test/app',
    '//evil.test',
    '//evil.test/app',
    '/\\evil.test',
    '/\\evil.test/app',
    '/appx',
    '/platformx/1',
    '/onboard/x',
    '/hs/x',
    '/auth/callback',
    '/app/../onboard/x',
    '/app/%2e%2e/onboard/x',
    'javascript:alert(1)',
    '/',
    '',
    undefined,
    null,
    42,
    { pathname: '/app' },
  ])('AC-45.17 ignores %s and opens /app', (value) => {
    expect(safeReturnAddress(value)).toBe('/app')
  })

  it('AC-45.16 reads the address of the page with its filters and fragment', () => {
    window.history.replaceState(null, '', '/app/employees?status=Active#history')

    expect(currentAddress()).toBe('/app/employees?status=Active#history')
  })
})
