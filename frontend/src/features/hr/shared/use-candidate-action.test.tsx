import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, renderHook } from '@testing-library/react'
import type { ReactNode } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { ApiFieldError, errorMessage } from '@/api/api-field-error'
import { useCandidateAction } from './use-candidate-action'

function setup() {
  const client = new QueryClient()
  const invalidate = vi.spyOn(client, 'invalidateQueries')
  const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>
  return { invalidate, ...renderHook(() => useCandidateAction(), { wrapper }) }
}

describe('useCandidateAction', () => {
  it('refreshes the candidate queries, plus any extra keys given for this call', async () => {
    const { result, invalidate } = setup()

    await act(() => result.current.run(() => Promise.resolve(1), [['employees']]))

    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toEqual([['candidates'], ['dashboard'], ['sensitive-views'], ['employees']])
  })

  it('refreshes only the candidate queries by default', async () => {
    const { result, invalidate } = setup()

    await act(() => result.current.run(() => Promise.resolve(1)))

    expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toEqual([['candidates'], ['dashboard'], ['sensitive-views']])
  })
})

describe('errorMessage', () => {
  it('reads the first server message of any API field error', () => {
    const error = new ApiFieldError({ title: 'x', errors: { status: ['Already converted.'] } })
    expect(errorMessage(error)).toBe('Already converted.')
    expect(errorMessage(new Error('x'))).toBe('The action failed. Please try again.')
  })
})
