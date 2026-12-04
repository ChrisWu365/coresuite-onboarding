import { describe, expect, it } from 'vitest'
import { ApiFieldError } from '@/api/api-field-error'
import { createQueryClient, shouldRetryQuery } from './query-retry'

const failed = (status: number) => new ApiFieldError(undefined, status)

describe('AC-01.31 query retry policy', () => {
  it.each([400, 401, 403, 404, 409])('does not retry a %i', (status) => {
    expect(shouldRetryQuery(0, failed(status))).toBe(false)
  })

  it.each([500, 502, 503])('retries a %i at most twice', (status) => {
    expect(shouldRetryQuery(0, failed(status))).toBe(true)
    expect(shouldRetryQuery(1, failed(status))).toBe(true)
    expect(shouldRetryQuery(2, failed(status))).toBe(false)
  })

  it('retries a network failure at most twice', () => {
    const network = new TypeError('Failed to fetch')
    expect(shouldRetryQuery(0, network)).toBe(true)
    expect(shouldRetryQuery(1, network)).toBe(true)
    expect(shouldRetryQuery(2, network)).toBe(false)
  })

  it('never retries an ApiFieldError without a status, or any other error', () => {
    expect(shouldRetryQuery(0, new ApiFieldError(undefined))).toBe(false)
    expect(shouldRetryQuery(0, new Error('bug'))).toBe(false)
    expect(shouldRetryQuery(0, 'oops')).toBe(false)
  })

  it('creates a client that uses the policy by default', () => {
    expect(createQueryClient().getDefaultOptions().queries?.retry).toBe(shouldRetryQuery)
  })
})
