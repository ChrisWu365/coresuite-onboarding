import { describe, expect, it } from 'vitest'
import { portalSchema } from './portal-schema'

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
