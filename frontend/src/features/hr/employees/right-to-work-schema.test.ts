import { describe, expect, it } from 'vitest'
import { rightToWorkFormSchema } from './right-to-work-schema'

const stored = { workRightsStatus: 'WorkVisa' as const, visaExpiryDate: '1999-01-01' }

describe('right to work form rules', () => {
  it('AC-56.7 lets an old stored date be saved unchanged, but not be typed anew', () => {
    const schema = rightToWorkFormSchema(stored)

    expect(schema.safeParse(stored).success).toBe(true)
    expect(schema.safeParse({ ...stored, visaExpiryDate: '1999-01-02' }).success).toBe(false)
    expect(schema.safeParse({ ...stored, workRightsStatus: 'StudentVisa' }).success).toBe(false)
  })
})
