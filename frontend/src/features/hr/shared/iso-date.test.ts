import { describe, expect, it } from 'vitest'
import { z } from 'zod'
import { isIsoDate, validIsoDate } from './iso-date'

describe('isIsoDate', () => {
  it.each(['2024-02-29', '2026-12-31', '2027-01-01', '2026-02-28', '0099-12-31', '0000-02-29'])('accepts %s', (value) => {
    expect(isIsoDate(value)).toBe(true)
  })

  it.each(['2026-02-30', '2026-02-31', '2026-02-29', '0001-02-29', '2026-2-3', '2026-13-01', '2026-00-10', 'abc', ''])(
    'rejects %j',
    (value) => {
      expect(isIsoDate(value)).toBe(false)
    },
  )
})

describe('validIsoDate', () => {
  const schema = z.string().refine(...validIsoDate('Bad date.'))

  it('lets an empty value through so optional fields can use it', () => {
    expect(schema.safeParse('').success).toBe(true)
  })

  it('reports the given message for an impossible date', () => {
    const result = schema.safeParse('2026-02-30')
    expect(result.success).toBe(false)
    expect(result.error?.issues[0]?.message).toBe('Bad date.')
  })
})
