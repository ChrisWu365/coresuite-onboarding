import { describe, expect, it } from 'vitest'
import { pageParam } from './page-param'

describe('pageParam', () => {
  it('AC-52.2 AC-52.3 keeps a whole page from 2 to 1,000,000 and drops everything else', () => {
    expect([2, '3', 1_000_000].map((value) => pageParam(value))).toEqual([2, 3, 1_000_000])
    expect([undefined, 1, 0, -2, 2.5, 'x', 1_000_001].map((value) => pageParam(value))).toEqual(Array(7).fill(undefined))
  })
})
