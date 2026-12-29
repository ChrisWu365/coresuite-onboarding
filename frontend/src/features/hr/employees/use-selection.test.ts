import { describe, expect, it } from 'vitest'
import { MAX_PEOPLE } from '@/features/hr/shared/bulk-limits'
import { addIds } from './use-selection'

const ids = (from: number, count: number) => Array.from({ length: count }, (_, i) => `id-${from + i}`)

describe('addIds', () => {
  it('AC-53.6 adds each id once and stops at 500', () => {
    expect(addIds(['id-1'], ['id-1', 'id-2'])).toEqual(['id-1', 'id-2'])
    const full = addIds(ids(0, 490), ids(490, 20))
    expect(full).toHaveLength(MAX_PEOPLE)
    expect(full.at(-1)).toBe('id-499')
    expect(addIds(full, ['extra'])).toEqual(full)
  })
})
