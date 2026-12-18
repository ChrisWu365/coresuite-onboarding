import { expect, test } from '@playwright/test'
import { codeForStep, decodeBase32, stepAt } from './support/totp'

// RFC 6238 appendix B, SHA-1: the secret is the ASCII text "12345678901234567890" (base32 below); the RFC lists 8 digits,
// the app uses the last 6. Needs no browser or stack: it guards the generator every other spec signs in with.
const rfcKey = 'GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ'

test('the generator matches the RFC 6238 SHA-1 test vectors', () => {
  const vectors: [number, string][] = [
    [59, '287082'],
    [1_111_111_109, '081804'],
    [1_111_111_111, '050471'],
    [1_234_567_890, '005924'],
    [2_000_000_000, '279037'],
  ]
  for (const [seconds, code] of vectors) expect(codeForStep(rfcKey, stepAt(seconds * 1000))).toBe(code)
})

test('a key shown in groups of four decodes like the bare key', () => {
  expect(decodeBase32('GEZD GNBV GY3T QOJQ').toString('ascii')).toBe('1234567890')
  expect(() => decodeBase32('not-base32!')).toThrow()
})
